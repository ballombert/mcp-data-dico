using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;

namespace DataDico.Shared.Sync;

public sealed record RelationSnapshot(string? Name, string Description, object From, object To, object ColumnPairs);

public static class RelationMerge
{
    public static string? Signature(DictionaryRelation relation) =>
        relation.From is null || relation.To is null || relation.ColumnPairs is null ? null
            : SnapshotJson.ToCanonical(new object[]
            {
                relation.From.Schema!, relation.From.Name!, relation.To.Schema!, relation.To.Name!,
                relation.ColumnPairs.Select(p => new[] { p.From!, p.To! })
            });

    public static string Signature(BusinessRelationEntity relation,
        IReadOnlyDictionary<long, CatalogObject> objects, IReadOnlyDictionary<long, CatalogColumn> columns) =>
        SnapshotJson.ToCanonical(new object[]
        {
            objects[relation.FromObjectId].Schema, objects[relation.FromObjectId].Name,
            objects[relation.ToObjectId].Schema, objects[relation.ToObjectId].Name,
            relation.ColumnPairs.OrderBy(p => p.Ordinal).Select(p => new[] { columns[p.FromColumnId].Name, columns[p.ToColumnId].Name })
        });

    public static IReadOnlyList<string> Differences(DictionaryRelation incoming, BusinessRelationEntity local,
        IReadOnlyDictionary<long, CatalogObject> objects, IReadOnlyDictionary<long, CatalogColumn> columns)
    {
        var differences = new List<string>();
        var from = objects[local.FromObjectId];
        var to = objects[local.ToObjectId];
        if (incoming.Name != local.Name) differences.Add("name");
        if (incoming.Description != local.Description) differences.Add("description");
        if (incoming.From?.Schema != from.Schema || incoming.From?.Name != from.Name ||
            incoming.To?.Schema != to.Schema || incoming.To?.Name != to.Name) differences.Add("endpoints");
        var localPairs = local.ColumnPairs.OrderBy(p => p.Ordinal)
            .Select(p => (columns[p.FromColumnId].Name, columns[p.ToColumnId].Name)).ToList();
        var incomingPairs = incoming.ColumnPairs!.Select(p => (p.From!, p.To!)).ToList();
        if (!incomingPairs.SequenceEqual(localPairs)) differences.Add("columnPairs");
        return differences;
    }

    public static RelationSnapshot Snapshot(BusinessRelationEntity relation,
        IReadOnlyDictionary<long, CatalogObject> objects, IReadOnlyDictionary<long, CatalogColumn> columns)
    {
        var from = objects[relation.FromObjectId];
        var to = objects[relation.ToObjectId];
        return new(relation.Name, relation.Description,
            new { schema = from.Schema, name = from.Name }, new { schema = to.Schema, name = to.Name },
            relation.ColumnPairs.OrderBy(p => p.Ordinal).Select(p => new
                { from = columns[p.FromColumnId].Name, to = columns[p.ToColumnId].Name }).ToList());
    }

    public static RelationSnapshot Snapshot(DictionaryRelation relation) => new(relation.Name, relation.Description!,
        new { schema = relation.From!.Schema, name = relation.From.Name },
        new { schema = relation.To!.Schema, name = relation.To.Name },
        relation.ColumnPairs!.Select(p => new { from = p.From, to = p.To }).ToList());
}
