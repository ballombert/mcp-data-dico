using DataDico.Features.Hosting.Startup;
using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;
using DataDico.Shared.Introspection;
using DataDico.Shared.Operations;

namespace DataDico.Features.Extraction.ExtractSchema;

public sealed class ExtractSchemaHandler(ConnectionSettingsFactory settingsFactory, IIntrospectorFactory introspectors,
    OperationRegistry registry, SnapshotStore store, TimeProvider time)
{
    public const string Kind = "extraction";

    /// <summary>Demarre l'extraction en arriere-plan ; leve <see cref="SourceException"/> si la source est inutilisable.</summary>
    public OperationContext Start(Source source, IReadOnlyList<string> schemas)
    {
        var settings = settingsFactory.Create(source);
        var introspector = introspectors.For(source.Engine);
        var sourceInfo = (source.Key, source.DisplayName, source.Engine, source.Database);

        return registry.Start(Kind, source.Id, source.DisplayName, async op =>
        {
            var result = await introspector.ExtractAsync(settings, schemas, op, op.Token);
            op.Step(OperationSteps.WritingSnapshot);
            var document = new SnapshotDocument
            {
                FormatVersion = SnapshotDocument.CurrentFormatVersion,
                Kind = SnapshotDocument.TechnicalSnapshotKind,
                Generator = new GeneratorInfo { Name = "datadico", Version = HealthEndpoints.Version },
                ExtractedAt = time.GetUtcNow(),
                Source = new SnapshotSource
                {
                    Key = sourceInfo.Key, DisplayName = sourceInfo.DisplayName, Engine = sourceInfo.Engine,
                    Database = sourceInfo.Database, ServerVersion = result.ServerVersion,
                },
                Scope = new SnapshotScope { Schemas = schemas.ToList(), Complete = result.Complete, Warnings = result.Warnings },
                Objects = result.Objects,
            };
            await store.SaveAsync(op.Id, document, op.Token);
            return (result.Complete, result.Warnings);
        });
    }
}
