using DataDico.Shared.Contract;
using DataDico.Shared.Sync;

namespace DataDico.Features.Sync.SchemaDrift;

public sealed record SchemaDriftOutcome(int Status, object? Body = null, string? ErrorCode = null,
    string? ErrorMessage = null, IReadOnlyList<ValidationIssue>? Issues = null);

public sealed record DriftChangeRow(string Schema, string Name, string Kind, string Change, string? Column,
    string? Before, string? After, bool Annotated, bool Truncated);

public sealed class SchemaDriftHandler(PreviewStore store)
{
    private const int DefaultPageSize = 25;
    private static readonly HashSet<string> ValidKinds =
        [ChangeKinds.Added, ChangeKinds.Modified, ChangeKinds.Retired, ChangeKinds.Reactivated, "renamed"];
    internal static readonly HashSet<string> ValidCodes =
    [
        "kind-changed", "comment-changed", "primary-key-changed",
        "unique-constraint-added", "unique-constraint-removed", "unique-constraint-changed",
        "foreign-key-added", "foreign-key-removed", "foreign-key-changed",
        "index-added", "index-removed", "index-changed",
        "column-added", "column-retired", "column-reactivated", "column-type-changed",
        "column-nullability-changed", "column-default-changed", "column-identity-changed",
        "column-computed-changed", "column-comment-changed", "column-ordinal-changed",
    ];

    public SchemaDriftOutcome Get(Guid previewId, string? change, string? code, string? schema, bool annotatedOnly,
        int? page, int? pageSize, string? search = null, string? kind = null, string? sort = null,
        string? direction = null)
    {
        if (!store.TryGet(previewId, out var preview))
            return new(404, ErrorCode: "preview-not-found", ErrorMessage: "Apercu introuvable (expire ou abandonne).");
        if (page is < 1 || pageSize is < 1 or > 500)
            return Invalid([new("$", "validation-failed", "Pagination invalide.")]);
        if (((long)(page ?? 1) - 1) * (pageSize ?? DefaultPageSize) > int.MaxValue)
            return Invalid([new("page", "validation-failed", "Page trop grande.")]);
        var validation = ValidateText(search, "search");
        if (validation is not null) return validation;
        if (sort is not null && sort is not ("object" or "change" or "type"))
            return Invalid([new("sort", "invalid-sort", "Tri invalide.")]);
        if (direction is not null && direction is not ("asc" or "desc"))
            return Invalid([new("direction", "invalid-sort", "Sens de tri invalide.")]);
        var kinds = Parse(change);
        var issues = kinds.Where(x => !ValidKinds.Contains(x))
            .Select(_ => new ValidationIssue("change", "unknown-change", "Type de changement inconnu.")).ToList();
        if (!string.IsNullOrEmpty(code) && !ValidCodes.Contains(code))
            issues.Add(new("code", "unknown-code", "Code de changement inconnu."));
        if (kind is not null && kind.Length > 200)
            issues.Add(new("kind", "value-too-long", "Valeur trop longue."));
        if (issues.Count > 0) return Invalid(issues);

        lock (preview!.SyncRoot)
        {
            var items = preview.Diff.Items
                .Where(x => x.Change != ChangeKinds.Unchanged)
                .Where(x => kinds.Count == 0 || kinds.Contains(x.Change))
                .Where(x => schema is null || x.Schema == schema)
                .Where(x => kind is null || x.Kind.Contains(kind, StringComparison.OrdinalIgnoreCase))
                .Where(x => search is null || $"{x.Schema}.{x.Name}".Contains(search, StringComparison.OrdinalIgnoreCase))
                .Where(x => !annotatedOnly || x.Annotated)
                .Where(x => code is null || x.Changes.Any(c => c.Code == code))
                .ToList();
            if (sort is not null)
            {
                var descending = direction == "desc";
                items = items.OrderBy(x => sort switch
                {
                    "change" => x.Change,
                    "type" => x.Kind,
                    _ => $"{x.Schema}.{x.Name}",
                }, Comparer<string>.Create((left, right) => CompareText(left, right, descending)))
                    .ThenBy(x => x.Schema, StringComparer.Ordinal)
                    .ThenBy(x => x.Name, StringComparer.Ordinal).ToList();
            }
            var currentPage = page ?? 1;
            var size = pageSize ?? DefaultPageSize;
            return new(200, new
            {
                items = items.Skip((currentPage - 1) * size).Take(size).Select(x => new
                {
                    change = x.Change, objectId = x.ObjectId, from = x.From, schema = x.Schema, name = x.Name,
                    kind = x.Kind, details = x.Details, columns = x.Columns, annotated = x.Annotated,
                    changes = code is null ? x.Changes : x.Changes.Where(c => c.Code == code).ToList(),
                    relationCount = x.RelationCount, relationsImpacted = x.RelationCount,
                }).ToList(),
                total = items.Count, page = currentPage, pageSize = size, previewVersion = preview.PreviewVersion,
            });
        }
    }

    public SchemaDriftOutcome GetRows(Guid previewId, string? objectName, string? column, string? change,
        bool annotatedOnly, string? sort, string? direction, int? page, int? pageSize)
    {
        if (!store.TryGet(previewId, out var preview))
            return new(404, ErrorCode: "preview-not-found", ErrorMessage: "Apercu introuvable (expire ou abandonne).");
        if (page is < 1 || pageSize is < 1 or > 500)
            return Invalid([new("$", "validation-failed", "Pagination invalide.")]);
        if (((long)(page ?? 1) - 1) * (pageSize ?? DefaultPageSize) > int.MaxValue)
            return Invalid([new("page", "validation-failed", "Page trop grande.")]);
        var issues = new List<ValidationIssue>();
        foreach (var (value, field) in new[] { (objectName, "object"), (column, "column"), (change, "change") })
        {
            if (value is not null && value.Length > 200)
                issues.Add(new(field, "value-too-long", "Valeur trop longue."));
        }
        if (!string.IsNullOrEmpty(change) && !ValidCodes.Contains(change))
            issues.Add(new("change", "unknown-code", "Code de changement inconnu."));
        if (sort is not null && sort is not ("object" or "column" or "change"))
            issues.Add(new("sort", "invalid-sort", "Tri invalide."));
        if (direction is not null && direction is not ("asc" or "desc"))
            issues.Add(new("direction", "invalid-sort", "Sens de tri invalide."));
        if (issues.Count > 0) return Invalid(issues);

        lock (preview!.SyncRoot)
        {
            var rows = preview.Diff.Items
                .Where(x => x.Change == ChangeKinds.Modified)
                .Where(x => !annotatedOnly || x.Annotated)
                .SelectMany(item => item.Changes.Where(c => change is null || c.Code == change)
                    .Where(c => !annotatedOnly || c.Annotated)
                    .Select(c => new DriftChangeRow(item.Schema, item.Name, item.Kind, c.Code, c.Column,
                        c.Before, c.After, c.Annotated, c.Truncated)))
                .Where(x => objectName is null ||
                    $"{x.Schema}.{x.Name}".Contains(objectName, StringComparison.OrdinalIgnoreCase))
                .Where(x => column is null ||
                    (x.Column?.Contains(column, StringComparison.OrdinalIgnoreCase) ?? false))
                .ToList();
            if (sort is not null)
            {
                var descending = direction == "desc";
                rows = rows.OrderBy(x => sort switch
                    {
                        "column" => x.Column,
                        "change" => x.Change,
                        _ => $"{x.Schema}.{x.Name}",
                    }, Comparer<string?>.Create((left, right) => CompareText(left, right, descending)))
                    .ThenBy(x => x.Schema, StringComparer.Ordinal)
                    .ThenBy(x => x.Name, StringComparer.Ordinal)
                    .ThenBy(x => x.Column, StringComparer.Ordinal)
                    .ThenBy(x => x.Change, StringComparer.Ordinal)
                    .ThenBy(x => x.Before, StringComparer.Ordinal)
                    .ThenBy(x => x.After, StringComparer.Ordinal).ToList();
            }

            var currentPage = page ?? 1;
            var size = pageSize ?? DefaultPageSize;
            return new(200, new
            {
                items = rows.Skip((currentPage - 1) * size).Take(size).ToList(),
                total = rows.Count, page = currentPage, pageSize = size, previewVersion = preview.PreviewVersion,
            });
        }
    }

    private SchemaDriftOutcome? ValidateText(string? value, string field) =>
        value is { Length: > 200 }
            ? Invalid([new(field, "value-too-long", "Valeur trop longue.")])
            : null;

    private static HashSet<string> Parse(string? value) =>
        (value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.Ordinal);

    private static int CompareText(string? left, string? right, bool descending)
    {
        if (left is null) return right is null ? 0 : 1;
        if (right is null) return -1;
        var comparison = StringComparer.OrdinalIgnoreCase.Compare(left, right);
        return descending ? -comparison : comparison;
    }

    private static SchemaDriftOutcome Invalid(IReadOnlyList<ValidationIssue> issues) =>
        new(400, ErrorCode: "validation-failed", ErrorMessage: "Filtres invalides.", Issues: issues);
}
