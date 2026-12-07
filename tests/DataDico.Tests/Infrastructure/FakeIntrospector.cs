using DataDico.Shared.Introspection;
using DataDico.Shared.Operations;

namespace DataDico.Tests.Infrastructure;

public sealed class FakeIntrospector : IIntrospectorFactory, ISchemaIntrospector
{
    public int Calls;
    public List<ConnectionSettings> Settings { get; } = [];
    public bool FailIfCalled { get; set; }

    public Func<ConnectionSettings, CancellationToken, Task<ConnectionTestResult>> Test { get; set; } =
        (_, _) => Task.FromResult(new ConnectionTestResult("8.4.0", 2));

    public Func<IReadOnlyList<SchemaInfo>> Schemas { get; set; } = () =>
        [new SchemaInfo("dd_sales", true), new SchemaInfo("dd_hr", false)];

    public Func<IReadOnlyList<string>, IProgressReporter, CancellationToken, Task<ExtractionResult>> Extract { get; set; } =
        (schemas, progress, _) =>
        {
            progress.Step(OperationSteps.ReadingObjects);
            var doc = TestData.Snapshot("ignored", schemas.ToArray());
            return Task.FromResult(new ExtractionResult("8.4.0", doc.Objects!, true, []));
        };

    public ISchemaIntrospector For(string engine) => this;

    private void Record(ConnectionSettings s)
    {
        Interlocked.Increment(ref Calls);
        lock (Settings) Settings.Add(s);
        if (FailIfCalled) throw new InvalidOperationException("Introspecteur appele alors qu'il ne devait pas l'etre.");
    }

    public Task<ConnectionTestResult> TestAsync(ConnectionSettings settings, CancellationToken ct)
    {
        Record(settings);
        return Test(settings, ct);
    }

    public Task<IReadOnlyList<SchemaInfo>> ListSchemasAsync(ConnectionSettings settings, CancellationToken ct)
    {
        Record(settings);
        return Task.FromResult(Schemas());
    }

    public Task<ExtractionResult> ExtractAsync(ConnectionSettings settings, IReadOnlyList<string> schemas, IProgressReporter progress, CancellationToken ct)
    {
        Record(settings);
        progress.Step(OperationSteps.Connecting);
        return Extract(schemas, progress, ct);
    }
}
