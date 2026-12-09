using DataDico.Shared.Contract;
using DataDico.Shared.Sync;

namespace DataDico.Features.Import.ResolveConflicts;

public sealed record ConflictOutcome(int Status, object? Body = null, string? ErrorCode = null,
    string? ErrorMessage = null, IReadOnlyList<ValidationIssue>? Issues = null);

public sealed class ResolveConflictsHandler(PreviewStore store, SnapshotLimits limits)
{
    private const int DefaultPageSize = 50;

    public ConflictOutcome Get(Guid previewId, string? type, int? page, int? pageSize)
    {
        if (!store.TryGet(previewId, out var preview)) return NotFound();
        if (pageSize is < 1 or > 500 || page is < 1)
            return Invalid([new("$", "validation-failed", "Pagination invalide.")]);
        lock (preview!.SyncRoot)
        {
            var items = preview.Diff.AnnotationConflicts.Concat(preview.Diff.RelationConflicts)
                .Where(x => type is null || x.Target.Type == type).ToList();
            var currentPage = page ?? 1;
            var size = pageSize ?? DefaultPageSize;
            return new(200, new
            {
                items = items.Skip((currentPage - 1) * size).Take(size),
                total = items.Count, page = currentPage, pageSize = size, previewVersion = preview.PreviewVersion,
            });
        }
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
