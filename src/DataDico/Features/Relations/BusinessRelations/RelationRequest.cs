namespace DataDico.Features.Relations.BusinessRelations;

public sealed record RelationRequest
{
    public long? FromObjectId { get; init; }
    public long? ToObjectId { get; init; }
    public string? Name { get; init; }
    public string? Description { get; init; }
    public List<RelationPairRequest>? ColumnPairs { get; init; }
}

public sealed record RelationPairRequest(long? FromColumnId, long? ToColumnId);
