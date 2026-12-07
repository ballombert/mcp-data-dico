using System.Data.Common;
using DataDico.Shared.Contract;
using Microsoft.Data.SqlClient;

namespace DataDico.Shared.Introspection.SqlServer;

public sealed class SqlServerIntrospector : IntrospectorBase
{
    private const string ObjectFilter = "o.type IN ('U', 'V') AND o.is_ms_shipped = 0";

    protected override DbConnection CreateConnection(ConnectionSettings s) => new SqlConnection(new SqlConnectionStringBuilder
    {
        DataSource = s.Port is null ? s.Host : $"{s.Host},{s.Port}",
        InitialCatalog = s.Database ?? "",
        UserID = s.Username,
        Password = s.Password,
        Encrypt = s.Encrypt ? SqlConnectionEncryptOption.Mandatory : SqlConnectionEncryptOption.Optional,
        TrustServerCertificate = s.TrustServerCertificate,
        ConnectTimeout = (int)s.ConnectTimeout.TotalSeconds,
        CommandTimeout = (int)s.CommandTimeout.TotalSeconds,
        PersistSecurityInfo = false,
        Pooling = false,
        ConnectRetryCount = 0,
        ApplicationName = "DataDico",
        ApplicationIntent = ApplicationIntent.ReadOnly,
    }.ConnectionString);

    protected override async Task<string> ReadServerVersionAsync(DbConnection conn, CancellationToken ct)
    {
        await using var cmd = Command(conn, "SELECT CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(128))");
        return Convert.ToString(await cmd.ExecuteScalarAsync(ct))!;
    }

    protected override async Task<IReadOnlyList<SchemaInfo>> ReadSchemasAsync(DbConnection conn, CancellationToken ct)
    {
        // sys.schemas liste tous les schemas : un schema n'est "visible" que si VIEW DEFINITION est accorde
        // ou si au moins un de ses objets est visible (droits partiels -> completude non prouvee).
        await using var cmd = Command(conn, $"""
            SELECT x.name, x.complete FROM (
              SELECT s.name, ISNULL(HAS_PERMS_BY_NAME(QUOTENAME(s.name), 'SCHEMA', 'VIEW DEFINITION'), 0) AS complete,
                     CASE WHEN EXISTS (SELECT 1 FROM sys.objects o WHERE o.schema_id = s.schema_id AND {ObjectFilter}) THEN 1 ELSE 0 END AS has_objects
              FROM sys.schemas s
              WHERE s.name NOT IN ('sys', 'INFORMATION_SCHEMA', 'guest') AND s.schema_id < 16384
            ) x
            WHERE x.complete = 1 OR x.has_objects = 1
            ORDER BY x.name
            """);
        return await cmd.ReadAllAsync(r => new SchemaInfo(r.Str(0), r.Int(1) == 1), ct);
    }

    protected override async Task<List<ObjectRow>> ReadObjectsAsync(DbConnection conn, IReadOnlyList<string> schemas, CancellationToken ct)
    {
        await using var cmd = Command(conn, "");
        cmd.CommandText = $"""
            SELECT s.name, o.name, o.type, CAST(ep.value AS nvarchar(max))
            FROM sys.objects o
            JOIN sys.schemas s ON s.schema_id = o.schema_id
            LEFT JOIN sys.extended_properties ep ON ep.class = 1 AND ep.major_id = o.object_id AND ep.minor_id = 0 AND ep.name = 'MS_Description'
            WHERE {ObjectFilter} AND s.name IN ({cmd.InClause(schemas)})
            """;
        return await cmd.ReadAllAsync(r => new ObjectRow(r.Str(0), r.Str(1),
            r.Str(2).Trim() == "V" ? ObjectKinds.View : ObjectKinds.Table, r.NStr(3)), ct);
    }

    protected override async Task<List<ColumnRow>> ReadColumnsAsync(DbConnection conn, IReadOnlyList<string> schemas, CancellationToken ct)
    {
        await using var cmd = Command(conn, "");
        cmd.CommandText = $"""
            SELECT s.name, o.name, c.name,
                   ROW_NUMBER() OVER (PARTITION BY c.object_id ORDER BY c.column_id),
                   CASE WHEN t.is_user_defined = 1 THEN SCHEMA_NAME(t.schema_id) + '.' + t.name ELSE t.name END,
                   bt.name, c.max_length, c.precision, c.scale, c.is_nullable,
                   dc.definition, c.is_identity, c.is_computed, cc.definition, CAST(ep.value AS nvarchar(max))
            FROM sys.columns c
            JOIN sys.objects o ON o.object_id = c.object_id
            JOIN sys.schemas s ON s.schema_id = o.schema_id
            JOIN sys.types t ON t.user_type_id = c.user_type_id
            LEFT JOIN sys.types bt ON bt.user_type_id = t.system_type_id
            LEFT JOIN sys.default_constraints dc ON dc.object_id = c.default_object_id
            LEFT JOIN sys.computed_columns cc ON cc.object_id = c.object_id AND cc.column_id = c.column_id
            LEFT JOIN sys.extended_properties ep ON ep.class = 1 AND ep.major_id = c.object_id AND ep.minor_id = c.column_id AND ep.name = 'MS_Description'
            WHERE {ObjectFilter} AND s.name IN ({cmd.InClause(schemas)})
            """;
        return await cmd.ReadAllAsync(r =>
        {
            var typeName = r.Str(4);
            var baseType = (r.NStr(5) ?? typeName).ToLowerInvariant();
            var (native, maxLength, precision, scale) = FormatType(typeName, baseType, r.Int(6), r.Int(7), r.Int(8));
            return new ColumnRow(r.Str(0), r.Str(1), new SnapshotColumn
            {
                Name = r.Str(2),
                Ordinal = r.Int(3),
                DataType = baseType,
                NativeType = native,
                MaxLength = maxLength,
                Precision = precision,
                Scale = scale,
                IsNullable = r.Bool(9),
                DefaultValue = r.NStr(10),
                IsIdentity = r.Bool(11),
                IsComputed = r.Bool(12),
                ComputedExpression = r.NStr(13),
                Comment = r.NStr(14),
            });
        }, ct);
    }

    internal static (string Native, long? MaxLength, int? Precision, int? Scale) FormatType(
        string typeName, string baseType, int maxLength, int precision, int scale)
    {
        var isAlias = !string.Equals(typeName, baseType, StringComparison.OrdinalIgnoreCase);
        string Name(string suffix) => isAlias ? typeName : baseType + suffix;
        switch (baseType)
        {
            case "varchar" or "char" or "varbinary" or "binary":
                return maxLength == -1 ? (Name("(max)"), null, null, null) : (Name($"({maxLength})"), maxLength, null, null);
            case "nvarchar" or "nchar":
                return maxLength == -1 ? (Name("(max)"), null, null, null) : (Name($"({maxLength / 2})"), maxLength / 2, null, null);
            case "decimal" or "numeric":
                return (Name($"({precision},{scale})"), null, precision, scale);
            case "datetime2" or "time" or "datetimeoffset":
                return (Name($"({scale})"), null, null, null);
            default:
                return (isAlias ? typeName : baseType, null, null, null);
        }
    }

    protected override async Task<(List<KeyRow>, List<ForeignKeyRow>)> ReadConstraintsAsync(DbConnection conn, IReadOnlyList<string> schemas, CancellationToken ct)
    {
        await using var keyCmd = Command(conn, "");
        keyCmd.CommandText = $"""
            SELECT s.name, o.name, kc.name, kc.type, col.name, ic.key_ordinal
            FROM sys.key_constraints kc
            JOIN sys.objects o ON o.object_id = kc.parent_object_id
            JOIN sys.schemas s ON s.schema_id = o.schema_id
            JOIN sys.index_columns ic ON ic.object_id = kc.parent_object_id AND ic.index_id = kc.unique_index_id
            JOIN sys.columns col ON col.object_id = ic.object_id AND col.column_id = ic.column_id
            WHERE ic.key_ordinal > 0 AND s.name IN ({keyCmd.InClause(schemas)})
            """;
        var keys = await keyCmd.ReadAllAsync(r => new KeyRow(r.Str(0), r.Str(1), r.Str(2), r.Str(3).Trim() == "PK", r.Str(4), r.Int(5)), ct);

        await using var fkCmd = Command(conn, "");
        fkCmd.CommandText = $"""
            SELECT s.name, o.name, fk.name, pc.name, fkc.constraint_column_id, rs.name, ro.name, rc.name,
                   fk.delete_referential_action_desc, fk.update_referential_action_desc
            FROM sys.foreign_keys fk
            JOIN sys.objects o ON o.object_id = fk.parent_object_id
            JOIN sys.schemas s ON s.schema_id = o.schema_id
            JOIN sys.objects ro ON ro.object_id = fk.referenced_object_id
            JOIN sys.schemas rs ON rs.schema_id = ro.schema_id
            JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id
            JOIN sys.columns pc ON pc.object_id = fkc.parent_object_id AND pc.column_id = fkc.parent_column_id
            JOIN sys.columns rc ON rc.object_id = fkc.referenced_object_id AND rc.column_id = fkc.referenced_column_id
            WHERE s.name IN ({fkCmd.InClause(schemas)})
            """;
        var fks = await fkCmd.ReadAllAsync(r => new ForeignKeyRow(r.Str(0), r.Str(1), r.Str(2), r.Str(3), r.Int(4),
            r.Str(5), r.Str(6), r.Str(7), r.NStr(8)?.Replace('_', ' '), r.NStr(9)?.Replace('_', ' ')), ct);
        return (keys, fks);
    }

    protected override async Task<List<IndexRow>> ReadIndexesAsync(DbConnection conn, IReadOnlyList<string> schemas, CancellationToken ct)
    {
        await using var cmd = Command(conn, "");
        cmd.CommandText = $"""
            SELECT s.name, o.name, i.name, i.is_unique, i.is_primary_key, i.type_desc, i.filter_definition,
                   c.name, ic.key_ordinal, ic.index_column_id, ic.is_descending_key, ic.is_included_column
            FROM sys.indexes i
            JOIN sys.objects o ON o.object_id = i.object_id
            JOIN sys.schemas s ON s.schema_id = o.schema_id
            JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
            JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
            WHERE i.type > 0 AND i.is_hypothetical = 0 AND {ObjectFilter} AND s.name IN ({cmd.InClause(schemas)})
            """;
        return await cmd.ReadAllAsync(r =>
        {
            var included = r.Bool(11);
            return new IndexRow(r.Str(0), r.Str(1), r.Str(2), r.Bool(3), r.Bool(4), r.NStr(5)?.ToLowerInvariant(), r.NStr(6),
                r.Str(7), null, included ? r.Int(9) : r.Int(8), r.Bool(10), included);
        }, ct);
    }
}
