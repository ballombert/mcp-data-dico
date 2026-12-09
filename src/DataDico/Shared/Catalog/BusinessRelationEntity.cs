using DataDico.Shared.Contract;

namespace DataDico.Shared.Catalog;

public static class RelationStatus
{
    public const string Valid = "valid";
    public const string Orphaned = "orphaned";
}

public sealed class BusinessRelationEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Key { get; set; } = Guid.NewGuid().ToString("N");
    public Guid SourceId { get; set; }
    public long FromObjectId { get; set; }
    public long ToObjectId { get; set; }
    public string? Signature { get; set; }
    public string? Name { get; set; }
    public string Description { get; set; } = "";
    public string Status { get; set; } = RelationStatus.Valid;
    public string OrphanReasonsJson { get; set; } = "[]";
    public long Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public List<BusinessRelationColumnEntity> ColumnPairs { get; set; } = [];

    public List<string> OrphanReasons
    {
        get => SnapshotJson.FromCanonical<List<string>>(OrphanReasonsJson) ?? [];
        set => OrphanReasonsJson = SnapshotJson.ToCanonical(value);
    }

    public void UpdateSignature() => Signature = RelationSignature.Compute(FromObjectId, ToObjectId, ColumnPairs);
}

public static class RelationSignature
{
    public static string Compute(long fromObjectId, long toObjectId, IEnumerable<BusinessRelationColumnEntity> pairs) =>
        $"{fromObjectId}:{toObjectId}|" + string.Join("|", pairs.OrderBy(p => p.Ordinal)
            .Select(p => $"{p.FromColumnId}:{p.ToColumnId}"));
}
