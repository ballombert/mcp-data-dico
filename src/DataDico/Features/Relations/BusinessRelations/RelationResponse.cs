namespace DataDico.Features.Relations.BusinessRelations;

public sealed record RelationResponse(Guid Id, string Key, string Type, string Status, IReadOnlyList<string> OrphanReasons,
    string? Name, string Description, RelationObjectResponse From, RelationObjectResponse To,
    IReadOnlyList<RelationPairResponse> ColumnPairs, long Version, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record RelationObjectResponse(long ObjectId, string QualifiedName);
public sealed record RelationColumnResponse(long ColumnId, string Name);
public sealed record RelationPairResponse(int Ordinal, RelationColumnResponse From, RelationColumnResponse To);
public sealed record RelationsPage(IReadOnlyList<RelationResponse> Items, int Total, int Page, int PageSize);
