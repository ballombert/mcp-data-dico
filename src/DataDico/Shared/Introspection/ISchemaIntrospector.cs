using DataDico.Shared.Contract;
using DataDico.Shared.Operations;

namespace DataDico.Shared.Introspection;

public sealed record ConnectionSettings(
    string Engine, string Host, int? Port, string? Database, string Username, string Password,
    bool Encrypt, bool TrustServerCertificate)
{
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(10);
    public TimeSpan CommandTimeout { get; init; } = TimeSpan.FromSeconds(30);

    public override string ToString() => $"{Engine}://{Host}:{Port}/{Database}";
}

public sealed record ConnectionTestResult(string ServerVersion, int VisibleSchemaCount);

public sealed record SchemaInfo(string Name, bool CompletenessProven);

public sealed record ExtractionResult(string ServerVersion, List<SnapshotObject> Objects, bool Complete, List<string> Warnings);

public interface ISchemaIntrospector
{
    Task<ConnectionTestResult> TestAsync(ConnectionSettings settings, CancellationToken ct);
    Task<IReadOnlyList<SchemaInfo>> ListSchemasAsync(ConnectionSettings settings, CancellationToken ct);
    Task<ExtractionResult> ExtractAsync(ConnectionSettings settings, IReadOnlyList<string> schemas, IProgressReporter progress, CancellationToken ct);
}

public interface IIntrospectorFactory
{
    ISchemaIntrospector For(string engine);
}

public sealed class IntrospectorFactory : IIntrospectorFactory
{
    public ISchemaIntrospector For(string engine) => engine switch
    {
        Engines.MySql => new MySql.MySqlIntrospector(),
        Engines.SqlServer => new SqlServer.SqlServerIntrospector(),
        _ => throw new ArgumentOutOfRangeException(nameof(engine)),
    };
}
