using System.Data.Common;
using DataDico.Shared.Operations;

namespace DataDico.Shared.Introspection;

/// <summary>Deroule commun : connexion, controle du perimetre puis lectures catalogue ordonnees.</summary>
public abstract class IntrospectorBase : ISchemaIntrospector
{
    protected abstract DbConnection CreateConnection(ConnectionSettings settings);
    protected abstract Task<string> ReadServerVersionAsync(DbConnection conn, CancellationToken ct);
    protected abstract Task<IReadOnlyList<SchemaInfo>> ReadSchemasAsync(DbConnection conn, CancellationToken ct);
    protected abstract Task<List<ObjectRow>> ReadObjectsAsync(DbConnection conn, IReadOnlyList<string> schemas, CancellationToken ct);
    protected abstract Task<List<ColumnRow>> ReadColumnsAsync(DbConnection conn, IReadOnlyList<string> schemas, CancellationToken ct);
    protected abstract Task<(List<KeyRow> Keys, List<ForeignKeyRow> ForeignKeys)> ReadConstraintsAsync(DbConnection conn, IReadOnlyList<string> schemas, CancellationToken ct);
    protected abstract Task<List<IndexRow>> ReadIndexesAsync(DbConnection conn, IReadOnlyList<string> schemas, CancellationToken ct);

    public Task<ConnectionTestResult> TestAsync(ConnectionSettings settings, CancellationToken ct) =>
        Guard(settings, async conn =>
        {
            var version = await ReadServerVersionAsync(conn, ct);
            var schemas = await ReadSchemasAsync(conn, ct);
            return new ConnectionTestResult(version, schemas.Count);
        }, ct);

    public Task<IReadOnlyList<SchemaInfo>> ListSchemasAsync(ConnectionSettings settings, CancellationToken ct) =>
        Guard(settings, conn => ReadSchemasAsync(conn, ct), ct);

    public Task<ExtractionResult> ExtractAsync(ConnectionSettings settings, IReadOnlyList<string> schemas,
        IProgressReporter progress, CancellationToken ct)
    {
        progress.Step(OperationSteps.Connecting);
        return Guard(settings, async conn =>
        {
            var version = await ReadServerVersionAsync(conn, ct);

            progress.Step(OperationSteps.CheckingScope);
            var visible = (await ReadSchemasAsync(conn, ct)).ToDictionary(s => s.Name, StringComparer.Ordinal);
            var warnings = new List<string>();
            foreach (var schema in schemas)
            {
                if (!visible.TryGetValue(schema, out var info))
                    throw new SourceException(SourceErrorCategories.SchemaInaccessible);
                if (!info.CompletenessProven)
                    warnings.Add($"completeness-not-proven:{schema}");
            }

            progress.Step(OperationSteps.ReadingObjects);
            var objects = await ReadObjectsAsync(conn, schemas, ct);
            progress.Count(objects.Count, 0);

            progress.Step(OperationSteps.ReadingColumns);
            var columns = await ReadColumnsAsync(conn, schemas, ct);
            progress.Count(objects.Count, columns.Count);

            progress.Step(OperationSteps.ReadingConstraints);
            var (keys, fks) = await ReadConstraintsAsync(conn, schemas, ct);

            progress.Step(OperationSteps.ReadingIndexes);
            var indexes = await ReadIndexesAsync(conn, schemas, ct);

            var assembled = SnapshotAssembler.Assemble(objects, columns, keys, fks, indexes);
            return new ExtractionResult(version, assembled, warnings.Count == 0, warnings);
        }, ct);
    }

    private async Task<T> Guard<T>(ConnectionSettings settings, Func<DbConnection, Task<T>> body, CancellationToken ct)
    {
        try
        {
            await using var conn = CreateConnection(settings);
            await conn.OpenAsync(ct);
            return await body(conn);
        }
        catch (Exception ex) when (ex is not SourceException && !(ex is OperationCanceledException && ct.IsCancellationRequested))
        {
            throw SourceErrors.Translate(ex, ct);
        }
    }

    protected static DbCommand Command(DbConnection conn, string sql)
    {
        var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.CommandTimeout = 30;
        return cmd;
    }
}
