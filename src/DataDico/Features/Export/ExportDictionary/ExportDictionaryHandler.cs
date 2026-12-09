using DataDico.Shared.Catalog;
using DataDico.Shared.Catalog.Annotations;
using DataDico.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Features.Export.ExportDictionary;

public sealed record ExportDictionaryResult(int Status, string? ErrorCode, SnapshotDocument? Document, string? SourceName);

public sealed class ExportDictionaryHandler(CatalogDbContext db, SnapshotLimits limits, TimeProvider time)
{
    public async Task<ExportDictionaryResult> HandleAsync(Guid sourceId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var source = await db.Sources.AsNoTracking().SingleOrDefaultAsync(s => s.Id == sourceId, ct);
        if (source is null) return new(404, "source-not-found", null, null);

        var objects = await db.CatalogObjects.AsNoTracking().Include(o => o.Columns)
            .Where(o => o.SourceId == sourceId).OrderBy(o => o.Schema).ThenBy(o => o.Name).ToListAsync(ct);
        if (objects.Count > limits.MaxObjects || objects.Any(o => o.Columns.Count > limits.MaxColumnsPerObject))
            return new(409, "export-limit-exceeded", null, source.DisplayName);
        var relations = await db.BusinessRelations.AsNoTracking().Include(r => r.ColumnPairs)
            .Where(r => r.SourceId == sourceId).ToListAsync(ct);
        if (relations.Count > limits.MaxRelations)
            return new(409, "export-limit-exceeded", null, source.DisplayName);

        var objectById = objects.ToDictionary(o => o.Id);
        var columnsById = objects.SelectMany(o => o.Columns).ToDictionary(c => c.Id);
        var document = new SnapshotDocument
        {
            FormatVersion = "1.1", Kind = SnapshotDocument.EnrichedDictionaryKind,
            Generator = new GeneratorInfo { Name = "DataDico", Version = "0.2.0" },
            ExportedAt = time.GetUtcNow(), ExtractedAt = null,
            Source = new SnapshotSource
            {
                Key = source.Key, DisplayName = source.DisplayName, Engine = source.Engine, Database = source.Database,
                ServerVersion = null, Annotation = ExportSourceAnnotation(source),
            },
            Scope = new SnapshotScope
            {
                Schemas = objects.Select(o => o.Schema).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList(),
                Complete = false, Warnings = [],
            },
            Objects = objects.Select(ExportObject).ToList(),
            Relations = relations.OrderBy(r => r.Key, StringComparer.Ordinal)
                .Select(r => ExportRelation(r, objectById, columnsById)).ToList(),
        };
        await tx.CommitAsync(ct);
        return new(200, null, document, source.DisplayName);
    }

    private static SnapshotObject ExportObject(CatalogObject o) => new()
    {
        Schema = o.Schema, Name = o.Name, Kind = o.Kind, Comment = o.NativeComment, Status = o.Status,
        Annotation = o.DescriptionStatus == DescriptionStatus.Undocumented && o.Domain is null && !o.IsIgnored ? null
            : new ObjectAnnotation
            {
                DescriptionStatus = o.DescriptionStatus, Description = o.Description, Domain = o.Domain, IsIgnored = o.IsIgnored
            },
        Columns = o.Columns.OrderBy(c => c.Ordinal).Select(c =>
        {
            var snapshot = CatalogMapping.ToSnapshotColumn(c);
            snapshot.Status = c.Status;
            snapshot.Annotation = c.DescriptionStatus == DescriptionStatus.Undocumented && !c.IsSensitive && c.EnumValues.Count == 0
                ? null : new ColumnAnnotation
                {
                    DescriptionStatus = c.DescriptionStatus, Description = c.Description, IsSensitive = c.IsSensitive,
                    EnumValues = c.EnumValues.Select(v => new EnumValueDocument { Value = v.Value, Label = v.Label }).ToList(),
                };
            return snapshot;
        }).ToList(),
        PrimaryKey = SnapshotJson.FromCanonical<SnapshotKey>(o.PrimaryKeyJson),
        UniqueConstraints = SnapshotJson.FromCanonical<List<SnapshotKey>>(o.UniqueConstraintsJson) ?? [],
        ForeignKeys = SnapshotJson.FromCanonical<List<SnapshotForeignKey>>(o.ForeignKeysJson) ?? [],
        Indexes = SnapshotJson.FromCanonical<List<SnapshotIndex>>(o.IndexesJson) ?? [],
    };

    private static SourceAnnotation? ExportSourceAnnotation(Source source) =>
        source.DescriptionStatus == DescriptionStatus.Undocumented ? null
            : new() { DescriptionStatus = source.DescriptionStatus, Description = source.Description };

    private static DictionaryRelation ExportRelation(BusinessRelationEntity relation,
        IReadOnlyDictionary<long, CatalogObject> objects, IReadOnlyDictionary<long, CatalogColumn> columns)
    {
        var from = objects[relation.FromObjectId];
        var to = objects[relation.ToObjectId];
        return new()
        {
            Key = relation.Key, Name = relation.Name, Description = relation.Description, Status = relation.Status,
            From = new() { Schema = from.Schema, Name = from.Name },
            To = new() { Schema = to.Schema, Name = to.Name },
            ColumnPairs = relation.ColumnPairs.OrderBy(p => p.Ordinal).Select(p =>
                new RelationColumnPair { From = columns[p.FromColumnId].Name, To = columns[p.ToColumnId].Name }).ToList(),
        };
    }
}
