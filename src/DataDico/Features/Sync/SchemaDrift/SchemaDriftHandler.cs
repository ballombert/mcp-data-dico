using DataDico.Shared.Contract;
using DataDico.Shared.Sync;

namespace DataDico.Features.Sync.SchemaDrift;

public sealed record SchemaDriftOutcome(int Status, object? Body = null, string? ErrorCode = null,
    string? ErrorMessage = null, IReadOnlyList<ValidationIssue>? Issues = null);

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
        int? page, int? pageSize)
    {
        if (!store.TryGet(previewId, out var preview))
            return new(404, ErrorCode: "preview-not-found", ErrorMessage: "Apercu introuvable (expire ou abandonne).");
        if (page is < 1 || pageSize is < 1 or > 500)
            return Invalid([new("$", "validation-failed", "Pagination invalide.")]);
        var kinds = Parse(change);
        var issues = kinds.Where(x => !ValidKinds.Contains(x))
            .Select(_ => new ValidationIssue("change", "unknown-change", "Type de changement inconnu.")).ToList();
        if (!string.IsNullOrEmpty(code) && !ValidCodes.Contains(code))
            issues.Add(new("code", "unknown-code", "Code de changement inconnu."));
        if (issues.Count > 0) return Invalid(issues);

        lock (preview!.SyncRoot)
        {
            var items = preview.Diff.Items
                .Where(x => x.Change != ChangeKinds.Unchanged)
                .Where(x => kinds.Count == 0 || kinds.Contains(x.Change))
                .Where(x => schema is null || x.Schema == schema)
                .Where(x => !annotatedOnly || x.Annotated)
                .Where(x => code is null || x.Changes.Any(c => c.Code == code))
                .Select(x => new
                {
                    change = x.Change, schema = x.Schema, name = x.Name, kind = x.Kind, details = x.Details,
                    annotated = x.Annotated,
                    changes = code is null ? x.Changes : x.Changes.Where(c => c.Code == code),
                }).ToList();
            var currentPage = page ?? 1;
            var size = pageSize ?? DefaultPageSize;
            return new(200, new
            {
                items = items.Skip((currentPage - 1) * size).Take(size),
                total = items.Count, page = currentPage, pageSize = size, previewVersion = preview.PreviewVersion,
            });
        }
    }

    private static HashSet<string> Parse(string? value) =>
        (value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.Ordinal);
    private static SchemaDriftOutcome Invalid(IReadOnlyList<ValidationIssue> issues) =>
        new(400, ErrorCode: "validation-failed", ErrorMessage: "Filtres invalides.", Issues: issues);
}
