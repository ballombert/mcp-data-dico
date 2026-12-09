using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Features.Catalog.BrowseCatalog;

public sealed class GetObjectHandler(CatalogDbContext db)
{
    public async Task<object?> HandleAsync(long id, CancellationToken ct)
    {
        var o = await db.CatalogObjects.AsNoTracking().Include(x => x.Columns).Include(x => x.Source)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        if (o is null) return null;
        var technical = CatalogMapping.ToSnapshotObject(o);

        var siblings = await db.CatalogObjects.AsNoTracking().Where(x => x.SourceId == o.SourceId)
            .Select(x => new { x.Id, x.Schema, x.Name }).ToListAsync(ct);
        var ids = siblings.ToDictionary(x => (x.Schema, x.Name), x => x.Id);
        var referencedBy = (await IncomingForeignKeys.ForObjectsAsync(db, o.SourceId, [o.Id], ct))
            .Select(item => new
            {
                objectId = item.FromObjectId,
                schema = item.FromSchema,
                name = item.FromName,
                qualifiedName = $"{item.FromSchema}.{item.FromName}",
                foreignKey = item.Name,
                columns = item.Columns,
                referencedColumns = item.RelatedColumns,
            })
            .ToList();

        var relationRows = await db.BusinessRelations.AsNoTracking().Include(r => r.ColumnPairs)
            .Where(r => r.FromObjectId == id || r.ToObjectId == id).ToListAsync(ct);
        var relationObjectIds = relationRows.SelectMany(r => new[] { r.FromObjectId, r.ToObjectId }).Distinct().ToList();
        var relationObjects = await db.CatalogObjects.AsNoTracking().Where(x => relationObjectIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => $"{x.Schema}.{x.Name}", ct);
        var relationColumnIds = relationRows.SelectMany(r => r.ColumnPairs.SelectMany(p => new[] { p.FromColumnId, p.ToColumnId })).ToList();
        var relationColumns = await db.CatalogColumns.AsNoTracking().Where(x => relationColumnIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var businessRelations = relationRows.Select(r => new
        {
            r.Id, r.Key, type = "business", r.Status, r.OrphanReasons, r.Name, r.Description, r.Version,
            direction = r.FromObjectId == id ? "outgoing" : "incoming",
            from = new { objectId = r.FromObjectId, qualifiedName = relationObjects[r.FromObjectId] },
            to = new { objectId = r.ToObjectId, qualifiedName = relationObjects[r.ToObjectId] },
            columnPairs = r.ColumnPairs.OrderBy(p => p.Ordinal).Select(p => new
            {
                p.Ordinal,
                from = new { columnId = p.FromColumnId, name = relationColumns[p.FromColumnId] },
                to = new { columnId = p.ToColumnId, name = relationColumns[p.ToColumnId] },
            }),
        });

        return new
        {
            id = o.Id, sourceId = o.SourceId, sourceName = o.Source!.DisplayName, schema = o.Schema, name = o.Name,
            qualifiedName = $"{o.Schema}.{o.Name}", kind = o.Kind, status = o.Status, retiredAt = o.RetiredAt,
            nativeComment = o.NativeComment, comment = o.NativeComment, updatedAt = o.UpdatedAt,
            annotation = new
            {
                o.DescriptionStatus, o.Description, o.Domain, o.IsIgnored,
            },
            annotationVersion = o.AnnotationVersion,
            columns = o.Columns.Where(c => c.Status == CatalogStatus.Active).OrderBy(c => c.Ordinal)
                .Select(c => new
                {
                    c.Id, c.Name, c.Ordinal, c.DataType, c.NativeType, c.MaxLength, c.Precision, c.Scale,
                    c.IsNullable, c.DefaultValue, c.IsIdentity, c.IsComputed, c.ComputedExpression,
                    NativeComment = c.NativeComment, Comment = c.NativeComment,
                    annotation = new
                    {
                        c.DescriptionStatus, c.Description, c.IsSensitive, EnumValues = c.EnumValues,
                    },
                    AnnotationVersion = c.AnnotationVersion,
                }),
            retiredColumns = o.Columns.Where(c => c.Status == CatalogStatus.Retired).OrderBy(c => c.Ordinal)
                .Select(c => new
                {
                    c.Id, c.Name, c.NativeType, c.RetiredAt,
                    annotation = new
                    {
                        c.DescriptionStatus, c.Description, c.IsSensitive, EnumValues = c.EnumValues,
                    },
                    AnnotationVersion = c.AnnotationVersion,
                }),
            primaryKey = technical.PrimaryKey,
            uniqueConstraints = technical.UniqueConstraints,
            foreignKeys = technical.ForeignKeys!.Select(fk => new
            {
                fk.Name, fk.Columns, fk.ReferencedSchema, fk.ReferencedObject, fk.ReferencedColumns, fk.OnDelete, fk.OnUpdate,
                referencedObjectId = ids.TryGetValue((fk.ReferencedSchema!, fk.ReferencedObject!), out var rid) ? rid : (long?)null,
            }),
            referencedBy,
            businessRelations,
            indexes = technical.Indexes,
        };
    }
}
