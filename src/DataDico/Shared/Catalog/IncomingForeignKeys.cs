using DataDico.Shared.Contract;
using DataDico.Shared.Mcp;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Shared.Catalog;

public sealed record IncomingForeignKey(
    long TargetObjectId,
    long FromObjectId,
    string FromSchema,
    string FromName,
    string? Name,
    IReadOnlyList<string> Columns,
    IReadOnlyList<string> RelatedColumns);

public static class IncomingForeignKeys
{
    public static async Task<IReadOnlyList<IncomingForeignKey>> ForObjectsAsync(
        CatalogDbContext db,
        Guid sourceId,
        IReadOnlyCollection<long> objectIds,
        CancellationToken ct)
    {
        if (objectIds.Count == 0)
            return [];

        var targets = await db.CatalogObjects.AsNoTracking()
            .Where(item => item.SourceId == sourceId && objectIds.Contains(item.Id))
            .Select(item => new { item.Id, item.Schema, item.Name })
            .ToListAsync(ct);
        if (targets.Count == 0)
            return [];

        var sources = await db.CatalogObjects.AsNoTracking()
            .Where(item => item.SourceId == sourceId)
            .VisibleObjects()
            .Select(item => new { item.Id, item.Schema, item.Name, item.ForeignKeysJson })
            .ToListAsync(ct);
        var incoming = new List<IncomingForeignKey>();
        foreach (var source in sources)
        foreach (var foreignKey in SnapshotJson.FromCanonical<List<SnapshotForeignKey>>(source.ForeignKeysJson) ?? [])
            if (foreignKey.ReferencedSchema is not null
                && foreignKey.ReferencedObject is not null
                && targets.FirstOrDefault(target =>
                    target.Schema == foreignKey.ReferencedSchema
                    && target.Name == foreignKey.ReferencedObject) is { } target)
                incoming.Add(new IncomingForeignKey(
                    target.Id,
                    source.Id,
                    source.Schema,
                    source.Name,
                    foreignKey.Name,
                    foreignKey.Columns ?? [],
                    foreignKey.ReferencedColumns ?? []));

        return incoming;
    }
}
