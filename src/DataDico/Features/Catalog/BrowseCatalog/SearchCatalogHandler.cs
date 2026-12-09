using DataDico.Shared.Catalog;
using DataDico.Shared.Catalog.Annotations;
using DataDico.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Features.Catalog.BrowseCatalog;

public sealed record SearchQuery(string? Q, Guid? SourceId, string? Schema, string? Kind, string? Domain, string? Filter, int Page, int PageSize);

public sealed record SearchItem(long Id, Guid SourceId, string SourceName, string Schema, string Name, string QualifiedName,
    string Kind, string Status, string? Summary, int ColumnCount, string DescriptionStatus, string? Domain, bool IsIgnored,
    string SummarySource);

public sealed record SearchResponse(IReadOnlyList<SearchItem> Items, int Total, int Page, int PageSize);

public static class SearchFilters
{
    public const string All = "all";
    public const string Undocumented = "undocumented";
    public const string Retired = "retired";
    public const string Cleared = "cleared";
    public const string Ignored = "ignored";
}

public sealed class SearchCatalogHandler(CatalogDbContext db)
{
    public const int MaxQueryLength = 200;
    public const int MaxPageSize = 100;

    public static IReadOnlyList<ValidationIssue> Validate(SearchQuery q)
    {
        var issues = new List<ValidationIssue>();
        if (q.Q is { Length: > MaxQueryLength }) issues.Add(new("q", "length", $"{MaxQueryLength} caracteres maximum."));
        if (q.Page < 1) issues.Add(new("page", "range", "page >= 1."));
        if (q.PageSize is < 1 or > MaxPageSize) issues.Add(new("pageSize", "range", $"pageSize entre 1 et {MaxPageSize}."));
        if (q.Kind is not null && !ObjectKinds.IsValid(q.Kind)) issues.Add(new("kind", "invalid-value", "table ou view."));
        if (q.Domain is { Length: > 100 }) issues.Add(new("domain", "length", "100 caracteres maximum."));
        if (q.Filter is not null and not (SearchFilters.All or SearchFilters.Undocumented or SearchFilters.Cleared
            or SearchFilters.Retired or SearchFilters.Ignored))
            issues.Add(new("filter", "invalid-value", "all, undocumented, cleared, retired ou ignored."));
        return issues;
    }

    public static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    public async Task<SearchResponse> HandleAsync(SearchQuery q, CancellationToken ct)
    {
        var query = db.CatalogObjects.AsNoTracking().AsQueryable();
        query = (q.Filter ?? SearchFilters.All) switch
        {
            SearchFilters.Retired => query.Where(o => o.Status == CatalogStatus.Retired),
            SearchFilters.Undocumented => query.Where(o => o.Status == CatalogStatus.Active
                && o.DescriptionStatus == DescriptionStatus.Undocumented
                && o.Description == null
                && o.Domain == null
                && !o.IsIgnored),
            SearchFilters.Cleared => query.Where(o => o.Status == CatalogStatus.Active
                && o.DescriptionStatus == DescriptionStatus.Cleared),
            SearchFilters.Ignored => query.Where(o => o.Status == CatalogStatus.Active && o.IsIgnored),
            _ => query.Where(o => o.Status == CatalogStatus.Active),
        };
        if (q.SourceId is { } sid) query = query.Where(o => o.SourceId == sid);
        if (!string.IsNullOrEmpty(q.Schema)) query = query.Where(o => o.Schema == q.Schema);
        if (!string.IsNullOrEmpty(q.Kind)) query = query.Where(o => o.Kind == q.Kind);
        if (!string.IsNullOrEmpty(q.Domain)) query = query.Where(o => o.Domain == q.Domain);
        if (!string.IsNullOrWhiteSpace(q.Q))
        {
            var pattern = $"%{EscapeLike(q.Q.Trim())}%";
            query = query.Where(o => EF.Functions.Like(o.Schema, pattern, "\\")
                                     || EF.Functions.Like(o.Name, pattern, "\\")
                                     || (o.NativeComment != null && EF.Functions.Like(o.NativeComment, pattern, "\\"))
                                     || (o.Description != null && EF.Functions.Like(o.Description, pattern, "\\"))
                                     || (o.Domain != null && EF.Functions.Like(o.Domain, pattern, "\\")));
        }

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderBy(o => o.Source!.DisplayName).ThenBy(o => o.SourceId).ThenBy(o => o.Schema).ThenBy(o => o.Name)
            .Skip((q.Page - 1) * q.PageSize).Take(q.PageSize)
            .Select(o => new
            {
                o.Id, o.SourceId, SourceName = o.Source!.DisplayName, o.Schema, o.Name, o.Kind, o.Status, o.NativeComment,
                o.Description, o.DescriptionStatus, o.Domain, o.IsIgnored,
                ColumnCount = o.Columns.Count(c => c.Status == CatalogStatus.Active),
            }).ToListAsync(ct);

        var items = rows.Select(r => new SearchItem(r.Id, r.SourceId, r.SourceName, r.Schema, r.Name, $"{r.Schema}.{r.Name}",
            r.Kind, r.Status, Truncate(r.DescriptionStatus == DescriptionStatus.Documented
                ? r.Description : r.NativeComment, 200), r.ColumnCount, r.DescriptionStatus, r.Domain, r.IsIgnored,
            r.DescriptionStatus == DescriptionStatus.Documented ? "annotation" : "native")).ToList();
        return new(items, total, q.Page, q.PageSize);
    }

    private static string? Truncate(string? s, int max) => s is null || s.Length <= max ? s : s[..(max - 1)] + "…";
}
