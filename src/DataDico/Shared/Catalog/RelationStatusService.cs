using Microsoft.EntityFrameworkCore;

namespace DataDico.Shared.Catalog;

public sealed class RelationStatusService(CatalogDbContext db)
{
    public async Task RecomputeAsync(IEnumerable<Guid> relationIds, CancellationToken ct)
    {
        var ids = relationIds.Distinct().ToArray();
        if (ids.Length == 0) return;
        await RecomputeQueryAsync(db.BusinessRelations.Where(r => ids.Contains(r.Id)), ct);
    }

    public async Task RecomputeForSourceAsync(Guid sourceId, CancellationToken ct) =>
        await RecomputeQueryAsync(db.BusinessRelations.Where(r => r.SourceId == sourceId), ct);

    public async Task RecomputeForObjectsAsync(IEnumerable<long> objectIds, CancellationToken ct)
    {
        var ids = objectIds.Distinct().ToArray();
        if (ids.Length == 0) return;
        await RecomputeQueryAsync(db.BusinessRelations.Where(r => ids.Contains(r.FromObjectId) || ids.Contains(r.ToObjectId)), ct);
    }

    private async Task RecomputeQueryAsync(IQueryable<BusinessRelationEntity> query, CancellationToken ct)
    {
        var relations = await query.Include(r => r.ColumnPairs).ToListAsync(ct);
        if (relations.Count == 0) return;
        var objectIds = relations.SelectMany(r => new[] { r.FromObjectId, r.ToObjectId }).Distinct().ToArray();
        var columnIds = relations.SelectMany(r => r.ColumnPairs.SelectMany(p => new[] { p.FromColumnId, p.ToColumnId }))
            .Distinct().ToArray();
        var objects = await db.CatalogObjects.AsNoTracking().Where(o => objectIds.Contains(o.Id))
            .ToDictionaryAsync(o => o.Id, o => o, ct);
        var columns = await db.CatalogColumns.AsNoTracking().Where(c => columnIds.Contains(c.Id)).ToListAsync(ct);
        var columnsById = columns.ToDictionary(c => c.Id, c => c);
        var columnObjects = await db.CatalogObjects.AsNoTracking()
            .Where(o => columns.Select(c => c.ObjectId).Contains(o.Id))
            .ToDictionaryAsync(o => o.Id, o => o, ct);
        foreach (var tracked in db.ChangeTracker.Entries<CatalogObject>().Select(e => e.Entity))
        {
            if (objects.ContainsKey(tracked.Id)) objects[tracked.Id] = tracked;
            if (columnObjects.ContainsKey(tracked.Id)) columnObjects[tracked.Id] = tracked;
        }
        foreach (var tracked in db.ChangeTracker.Entries<CatalogColumn>().Select(e => e.Entity))
            if (columnsById.ContainsKey(tracked.Id)) columnsById[tracked.Id] = tracked;

        foreach (var relation in relations)
        {
            var result = Evaluate(relation, objects, columnsById, columnObjects);
            relation.Status = result.Status;
            relation.OrphanReasons = result.Reasons.ToList();
        }
    }

    public static (string Status, IReadOnlyList<string> Reasons) Evaluate(BusinessRelationEntity relation,
        IReadOnlyDictionary<long, CatalogObject> objects, IReadOnlyDictionary<long, CatalogColumn> columns,
        IReadOnlyDictionary<long, CatalogObject> columnObjects)
    {
        var reasons = new List<string>();
        if (!objects.TryGetValue(relation.FromObjectId, out var from) || from.Status != CatalogStatus.Active)
            reasons.Add("from-object-retired");
        if (!objects.TryGetValue(relation.ToObjectId, out var to) || to.Status != CatalogStatus.Active)
            reasons.Add("to-object-retired");
        foreach (var pair in relation.ColumnPairs.OrderBy(p => p.Ordinal))
        foreach (var columnId in new[] { pair.FromColumnId, pair.ToColumnId })
            if (columns.TryGetValue(columnId, out var column)
                && column.Status != CatalogStatus.Active
                && columnObjects.TryGetValue(column.ObjectId, out var obj))
                reasons.Add($"column-retired:{obj.Schema}.{obj.Name}.{column.Name}");
        var distinct = reasons.Distinct(StringComparer.Ordinal).ToList();
        return (distinct.Count == 0 ? RelationStatus.Valid : RelationStatus.Orphaned, distinct);
    }
}
