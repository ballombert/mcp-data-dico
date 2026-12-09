using DataDico.Shared.Catalog;
using DataDico.Shared.Catalog.Annotations;
using DataDico.Shared.Contract;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Features.Catalog.BrowseCatalog;

public sealed record SearchQuery(string? Q, Guid? SourceId, string? Schema, string? Kind, string? Domain, string? Filter,
    int Page, int PageSize, string? Sort, string? Direction, string? SchemaContains, bool IncludeDomainDescendants);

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
        if (q.Page > 0 && q.PageSize > 0 && ((long)q.Page - 1) * q.PageSize > int.MaxValue)
            issues.Add(new("page", "range", "La page demandee depasse la limite de pagination."));
        if (q.Kind is not null && !ObjectKinds.IsValid(q.Kind)) issues.Add(new("kind", "invalid-value", "table ou view."));
        if (q.Domain is { Length: > 100 }) issues.Add(new("domain", "length", "100 caracteres maximum."));
        if (q.SchemaContains is { Length: > MaxQueryLength }) issues.Add(new("schemaContains", "length", $"{MaxQueryLength} caracteres maximum."));
        if (q.Filter is not null and not (SearchFilters.All or SearchFilters.Undocumented or SearchFilters.Cleared
            or SearchFilters.Retired or SearchFilters.Ignored))
            issues.Add(new("filter", "invalid-value", "all, undocumented, cleared, retired ou ignored."));
        if (q.Sort is not null and not ("object" or "source" or "kind" or "columns"))
            issues.Add(new("sort", "invalid-value", "object, source, kind ou columns."));
        if (q.Direction is not null and not ("asc" or "desc"))
            issues.Add(new("direction", "invalid-value", "asc ou desc."));
        if (q.Direction is not null && q.Sort is null)
            issues.Add(new("direction", "invalid-value", "Un tri est requis."));
        return issues;
    }

    public async Task<SearchResponse> HandleAsync(SearchQuery q, CancellationToken ct)
    {
        var connection = (SqliteConnection)db.Database.GetDbConnection();
        connection.CreateFunction<string?, string, bool>("datadico_contains",
            (value, term) => value?.Contains(term, StringComparison.OrdinalIgnoreCase) == true);
        connection.CreateCollation("datadico_nocase",
            (left, right) => StringComparer.OrdinalIgnoreCase.Compare(left, right));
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
        if (!string.IsNullOrWhiteSpace(q.SchemaContains))
        {
            var schemaTerm = q.SchemaContains.Trim();
            query = query.Where(o => CatalogText.Contains(o.Schema, schemaTerm));
        }
        if (!string.IsNullOrEmpty(q.Kind)) query = query.Where(o => o.Kind == q.Kind);
        if (!string.IsNullOrEmpty(q.Domain))
        {
            if (Guid.TryParse(q.Domain, out var domainId))
            {
                var selectedIds = new HashSet<Guid> { domainId };
                if (q.IncludeDomainDescendants)
                {
                    var domains = await db.CatalogDomains.AsNoTracking().ToListAsync(ct);
                    var stack = new Stack<Guid>(selectedIds);
                    while (stack.Count > 0)
                    {
                        var parent = stack.Pop();
                        foreach (var child in domains.Where(x => x.ParentId == parent))
                            if (selectedIds.Add(child.Id)) stack.Push(child.Id);
                    }
                }
                var objectIds = await db.CatalogObjectDomains.AsNoTracking()
                    .Where(x => selectedIds.Contains(x.DomainId))
                    .Select(x => x.ObjectId)
                    .Distinct()
                    .ToListAsync(ct);
                query = query.Where(o => objectIds.Contains(o.Id));
            }
            else
            {
                query = query.Where(o => o.Domain == q.Domain);
            }
        }
        if (!string.IsNullOrWhiteSpace(q.Q))
        {
            var term = q.Q.Trim();
            query = query.Where(o => CatalogText.Contains(o.Schema, term)
                                     || CatalogText.Contains(o.Name, term)
                                     || CatalogText.Contains(o.NativeComment, term)
                                     || CatalogText.Contains(o.Description, term)
                                     || CatalogText.Contains(o.Domain, term));
        }

        var total = await query.CountAsync(ct);
        var descending = q.Direction == "desc";
        var ordered = q.Sort switch
        {
            "object" => descending
                ? query.OrderByDescending(o => EF.Functions.Collate(o.Schema + "." + o.Name, "datadico_nocase"))
                : query.OrderBy(o => EF.Functions.Collate(o.Schema + "." + o.Name, "datadico_nocase")),
            "source" => descending
                ? query.OrderByDescending(o => EF.Functions.Collate(o.Source!.DisplayName, "datadico_nocase"))
                : query.OrderBy(o => EF.Functions.Collate(o.Source!.DisplayName, "datadico_nocase")),
            "kind" => descending
                ? query.OrderByDescending(o => EF.Functions.Collate(o.Kind, "datadico_nocase"))
                : query.OrderBy(o => EF.Functions.Collate(o.Kind, "datadico_nocase")),
            "columns" => descending
                ? query.OrderByDescending(o => o.Columns.Count(c => c.Status == CatalogStatus.Active))
                : query.OrderBy(o => o.Columns.Count(c => c.Status == CatalogStatus.Active)),
            _ => query.OrderBy(o => o.Source!.DisplayName).ThenBy(o => o.SourceId).ThenBy(o => o.Schema).ThenBy(o => o.Name),
        };
        var rows = await ordered.ThenBy(o => o.Id)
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
