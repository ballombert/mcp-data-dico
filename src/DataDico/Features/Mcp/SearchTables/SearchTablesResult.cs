using System.ComponentModel.DataAnnotations;
using DataDico.Shared.Mcp;

namespace DataDico.Features.Mcp.SearchTables;

public sealed record SearchTablesResult(
    IReadOnlyList<SearchTableItem> Items,
    int Total,
    int Returned,
    int Limit,
    bool HasMore,
    string? NextCursor);

public sealed record SearchTableItem(
    string Datasource,
    string DatasourceName,
    string Schema,
    string Name,
    [property: MaxLength(QualifiedName.MaxLength)] string QualifiedName,
    string Kind,
    string? Domain,
    string? Summary,
    string? SummarySource,
    bool SummaryTruncated,
    int ColumnCount,
    IReadOnlyList<string> MatchedIn);
