using DataDico.Features.Import.ResolveConflicts;
using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;
using DataDico.Shared.Sync;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Features.Sync.RenameMapping;

public sealed record RenameOutcome(int Status, object? Body = null, string? ErrorCode = null,
    string? ErrorMessage = null, IReadOnlyList<ValidationIssue>? Issues = null);

public sealed class RenameMappingHandler(CatalogDbContext db, PreviewStore store, SnapshotLimits limits)
{
    public async Task<RenameOutcome> ReplaceAsync(Guid previewId, RenameRequest? request, CancellationToken ct)
    {
        if (!store.TryGet(previewId, out var preview))
            return new(404, ErrorCode: "preview-not-found", ErrorMessage: "Apercu introuvable (expire ou abandonne).");
        if (preview!.Document.Kind != SnapshotDocument.TechnicalSnapshotKind)
            return new(400, ErrorCode: "rename-not-supported-for-kind",
                ErrorMessage: "Les renommages ne sont disponibles que pour un instantane technique.");

        var raw = request?.Items;
        var validation = Validate(raw);
        if (validation.Count > 0)
            return new(400, ErrorCode: "validation-failed", ErrorMessage: "Associations de renommage invalides.", Issues: validation);

        var renames = raw!.Select(x => new RenameAssociation(x!.FromObjectId!.Value, x.To!.Schema ?? "", x.To.Name ?? "")).ToList();
        var existing = preview.SourceId is null
            ? []
            : await db.CatalogObjects.AsNoTracking().Include(o => o.Columns)
                .Where(o => o.SourceId == preview.SourceId).ToListAsync(ct);
        var relations = preview.SourceId is null
            ? []
            : await db.BusinessRelations.AsNoTracking().Include(r => r.ColumnPairs)
                .Where(r => r.SourceId == preview.SourceId).ToListAsync(ct);
        var source = preview.SourceId is null
            ? null
            : await db.Sources.AsNoTracking().FirstOrDefaultAsync(s => s.Id == preview.SourceId, ct);

        RenameOutcome? outcome = null;
        if (!store.TryUpdate(previewId, preview, current =>
        {
            var plan = ImportPlanner.Build(current.Document, source, existing, relations, current.Resolutions, renames);
            if (plan.Diff.RenameErrors.Count > 0)
            {
                outcome = new(409, ErrorCode: "rename-collision",
                    ErrorMessage: "Une ou plusieurs associations de renommage sont en collision.",
                    Issues: plan.Diff.RenameErrors);
                return;
            }

            current.Renames.Clear();
            current.Renames.AddRange(renames);
            current.Diff = plan.Diff;
            current.Fingerprint = plan.Fingerprint;
            current.FingerprintEntries = plan.FingerprintEntries;
            current.PreviewVersion++;
            outcome = new(200, ResolveConflictsHandler.PreviewResponse(current));
        }))
            return new(404, ErrorCode: "preview-not-found", ErrorMessage: "Apercu introuvable (expire ou applique).");
        return outcome!;
    }

    private List<ValidationIssue> Validate(List<RenameRequestItem?>? items)
    {
        if (items is null) return [new("items", "required", "La liste des associations est requise.")];
        var issues = new List<ValidationIssue>();
        if (items.Count > limits.MaxRenames)
            issues.Add(new("items", "too-many-renames", $"Maximum {limits.MaxRenames} renommages."));
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (item?.FromObjectId is null)
                issues.Add(new($"items[{i}].fromObjectId", "required", "L'identifiant source est requis."));
            if (item?.To is null)
                issues.Add(new($"items[{i}].to", "required", "La cible est requise."));
        }
        return issues;
    }
}
