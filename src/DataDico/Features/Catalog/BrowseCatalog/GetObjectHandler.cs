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
            .Select(x => new { x.Id, x.Schema, x.Name, x.Status, x.ForeignKeysJson }).ToListAsync(ct);
        var ids = siblings.ToDictionary(x => (x.Schema, x.Name), x => x.Id);

        var referencedBy = new List<object>();
        foreach (var s in siblings.Where(s => s.Status == CatalogStatus.Active))
            foreach (var fk in SnapshotJson.FromCanonical<List<SnapshotForeignKey>>(s.ForeignKeysJson) ?? [])
                if (fk.ReferencedSchema == o.Schema && fk.ReferencedObject == o.Name)
                    referencedBy.Add(new
                    {
                        objectId = s.Id, schema = s.Schema, name = s.Name, qualifiedName = $"{s.Schema}.{s.Name}",
                        foreignKey = fk.Name, columns = fk.Columns, referencedColumns = fk.ReferencedColumns,
                    });

        return new
        {
            id = o.Id, sourceId = o.SourceId, sourceName = o.Source!.DisplayName, schema = o.Schema, name = o.Name,
            qualifiedName = $"{o.Schema}.{o.Name}", kind = o.Kind, status = o.Status, retiredAt = o.RetiredAt,
            comment = o.NativeComment, updatedAt = o.UpdatedAt,
            columns = technical.Columns,
            retiredColumns = o.Columns.Where(c => c.Status == CatalogStatus.Retired).OrderBy(c => c.Ordinal)
                .Select(c => new { c.Name, c.NativeType, c.RetiredAt }),
            primaryKey = technical.PrimaryKey,
            uniqueConstraints = technical.UniqueConstraints,
            foreignKeys = technical.ForeignKeys!.Select(fk => new
            {
                fk.Name, fk.Columns, fk.ReferencedSchema, fk.ReferencedObject, fk.ReferencedColumns, fk.OnDelete, fk.OnUpdate,
                referencedObjectId = ids.TryGetValue((fk.ReferencedSchema!, fk.ReferencedObject!), out var rid) ? rid : (long?)null,
            }),
            referencedBy,
            indexes = technical.Indexes,
        };
    }
}
