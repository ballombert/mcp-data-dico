namespace DataDico.Features.Mcp.ListDatasources;

public sealed record ListDatasourcesResult(
    IReadOnlyList<ListDatasourceItem> Items,
    int Total,
    int Returned,
    int Limit,
    bool HasMore,
    string? NextCursor);

public sealed record ListDatasourceItem(
    string Datasource,
    string DisplayName,
    string? Description,
    string Engine,
    int SchemaCount,
    IReadOnlyList<string> Schemas,
    bool SchemasTruncated,
    int ObjectCount,
    DateTimeOffset? LastImportedAt,
    bool ConnectionConfigured);
