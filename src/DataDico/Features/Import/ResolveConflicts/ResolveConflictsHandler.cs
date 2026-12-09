using DataDico.Shared.Contract;
using DataDico.Shared.Sync;

namespace DataDico.Features.Import.ResolveConflicts;

public sealed record ConflictOutcome(int Status, object? Body = null, string? ErrorCode = null,
    string? ErrorMessage = null, IReadOnlyList<ValidationIssue>? Issues = null);

public sealed class ResolveConflictsHandler(PreviewStore store, SnapshotLimits limits)
{
    private const int DefaultPageSize = 50;

    public ConflictOutcome Get(Guid previewId, string? type, string? target, string? choice, string? sort,
        string? direction, int? page, int? pageSize)
    {
        if (!store.TryGet(previewId, out var preview)) return NotFound();
        if (pageSize is < 1 or > 500 || page is < 1)
            return Invalid([new("$", "validation-failed", "Pagination invalide.")]);
        if (((long)(page ?? 1) - 1) * (pageSize ?? DefaultPageSize) > int.MaxValue)
            return Invalid([new("page", "validation-failed", "Page trop grande.")]);
        if (target is { Length: > 200 })
            return Invalid([new("target", "value-too-long", "Valeur trop longue.")]);
        if (choice is not null && choice is not (ResolutionChoices.KeepLocal or ResolutionChoices.Replace))
            return Invalid([new("choice", "invalid-choice", "Choix invalide.")]);
        if (sort is not null && sort is not ("target" or "choice"))
            return Invalid([new("sort", "invalid-sort", "Tri invalide.")]);
        if (direction is not null && direction is not ("asc" or "desc"))
            return Invalid([new("direction", "invalid-sort", "Sens de tri invalide.")]);
        lock (preview!.SyncRoot)
        {
            var items = preview.Diff.AnnotationConflicts.Concat(preview.Diff.RelationConflicts)
                .Where(x => type is null || x.Target.Type == type)
                .Where(x => target is null || TargetText(x).Contains(target, StringComparison.OrdinalIgnoreCase))
                .Where(x => choice is null || x.Choice == choice)
                .ToList();
            if (sort is not null)
            {
                var descending = direction == "desc";
                items = items.OrderBy(x => sort == "target" ? TargetText(x) : x.Choice,
                        Comparer<string>.Create((left, right) => CompareText(left, right, descending)))
                    .ThenBy(x => x.Id, StringComparer.Ordinal).ToList();
            }
            var currentPage = page ?? 1;
            var size = pageSize ?? DefaultPageSize;
            return new(200, new
            {
                items = items.Skip((currentPage - 1) * size).Take(size).ToList(),
                total = items.Count, page = currentPage, pageSize = size, previewVersion = preview.PreviewVersion,
            });
        }
    }

    private static string TargetText(ConflictItem item)
    {
        var target = item.Target;
        if (target.Type == "relation") return $"Relation {target.RelationKey}";
        return string.Join('.', new[] { target.Schema, target.Object, target.Column }
            .Where(x => !string.IsNullOrEmpty(x)));
    }

    private static int CompareText(string? left, string? right, bool descending)
    {
        if (left is null) return right is null ? 0 : 1;
        if (right is null) return -1;
        var comparison = StringComparer.OrdinalIgnoreCase.Compare(left, right);
        return descending ? -comparison : comparison;
    }

    public ConflictOutcome Resolve(Guid previewId, ResolutionRequest request)
    {
        if (!store.TryGet(previewId, out var preview)) return NotFound();
        var items = request.Items ?? [];
        var issues = new List<ValidationIssue>();
        if (items.Count > limits.MaxResolutions)
            issues.Add(new("items", "too-many-resolutions", $"Maximum {limits.MaxResolutions} resolutions."));
        if (request.All is not null && !ResolutionChoices.IsValid(request.All))
            issues.Add(new("all", "invalid-choice", "Choix invalide."));
        lock (preview!.SyncRoot)
        {
            if (request.PreviewVersion is { } version && version != preview.PreviewVersion)
                return new(409, ErrorCode: "preview-changed", ErrorMessage: "L'apercu a change. Rechargez les conflits.");
            var conflicts = preview.Diff.AnnotationConflicts.Concat(preview.Diff.RelationConflicts).ToList();
            var ids = conflicts.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var item in items)
            {
                if (item.Id is null || !ids.Contains(item.Id))
                    issues.Add(new("items", "unknown-conflict-item", "Element de conflit inconnu."));
                if (!ResolutionChoices.IsValid(item.Choice))
                    issues.Add(new("items", "invalid-choice", "Choix invalide."));
            }
            if (issues.Count > 0) return Invalid(issues);

            var all = request.All ?? ResolutionChoices.KeepLocal;
            preview.Resolutions.Clear();
            foreach (var conflict in conflicts) preview.Resolutions[conflict.Id] = all;
            foreach (var item in items) preview.Resolutions[item.Id!] = item.Choice!;
            preview.Diff.AnnotationConflicts = preview.Diff.AnnotationConflicts
                .Select(x => x with { Choice = preview.Resolutions[x.Id] }).ToList();
            preview.Diff.RelationConflicts = preview.Diff.RelationConflicts
                .Select(x => x with { Choice = preview.Resolutions[x.Id] }).ToList();
            preview.PreviewVersion++;
            preview.Fingerprint = ImportPlanner.Fingerprint(preview.FingerprintEntries, preview.Diff.Items, preview.Resolutions);
            return new(200, PreviewResponse(preview));
        }
    }

    internal static object PreviewResponse(ImportPreview preview) => new
    {
        previewId = preview.Id, status = "ready", previewVersion = preview.PreviewVersion,
        document = new
        {
            kind = preview.Document.Kind, sourceKey = preview.Document.Source!.Key,
            sourceName = preview.Document.Source.DisplayName, engine = preview.Document.Source.Engine,
            schemas = preview.Document.Scope!.Schemas, complete = preview.Document.Scope.Complete,
            objectCount = preview.Document.Objects!.Count, extractedAt = preview.Document.ExtractedAt,
        },
        target = new { sourceId = preview.SourceId, displayName = preview.Document.Source.DisplayName, match = preview.Match,
            revision = preview.Revision },
        candidates = Array.Empty<object>(), diff = preview.Diff.ToResponse(),
        annotations = preview.Diff.Annotations.ToResponse(preview.Diff.AnnotationConflicts),
        relations = preview.Diff.Relations.ToResponse(preview.Diff.RelationConflicts, preview.Diff.RelationImpacts),
        retirement = new { applied = preview.Diff.Retirement.Applied, reason = preview.Diff.Retirement.Reason,
            absentNotRetired = preview.Diff.Retirement.Conflicts, warnings = preview.Diff.Retirement.Warnings },
        warnings = preview.Diff.Warnings,
    };

    private static ConflictOutcome NotFound() =>
        new(404, ErrorCode: "preview-not-found", ErrorMessage: "Apercu introuvable (expire ou abandonne).");
    private static ConflictOutcome Invalid(IReadOnlyList<ValidationIssue> issues) =>
        new(400, ErrorCode: "validation-failed", ErrorMessage: "Resolutions invalides.", Issues: issues);
}
