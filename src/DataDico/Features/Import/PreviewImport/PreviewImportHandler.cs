using DataDico.Features.Import.ResolveSource;
using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Features.Import.PreviewImport;

public sealed record PreviewOutcome(int Status, object Body, string? ErrorCode = null, string? ErrorMessage = null,
    IReadOnlyList<ValidationIssue>? Issues = null);

public sealed class PreviewImportHandler(CatalogDbContext db, SnapshotValidator validator, SourceResolver resolver,
    PreviewStore store, TimeProvider time)
{
    public async Task<PreviewOutcome> HandleAsync(Stream content, string? resolution, Guid? targetSourceId, CancellationToken ct)
    {
        SnapshotDocument doc;
        try
        {
            doc = await SnapshotJson.ReadAsync(content, ct);
        }
        catch (SnapshotFormatException ex)
        {
            return Invalid([new("$", "invalid-json", ex.Message)]);
        }

        var issues = validator.Validate(doc);
        if (issues.Count > 0) return Invalid(issues);
        SnapshotNormalizer.Normalize(doc);

        var resolved = await resolver.ResolveAsync(doc.Source!, resolution, targetSourceId, ct);
        if (resolved.ErrorCode is not null)
            return new(resolved.ErrorStatus, new { }, resolved.ErrorCode, resolved.ErrorMessage);

        var summary = new
        {
            kind = doc.Kind, sourceKey = doc.Source!.Key, sourceName = doc.Source.DisplayName, engine = doc.Source.Engine,
            schemas = doc.Scope!.Schemas, complete = doc.Scope.Complete, objectCount = doc.Objects!.Count, extractedAt = doc.ExtractedAt,
        };

        if (resolved.RequiresResolution)
            return new(200, new
            {
                previewId = (Guid?)null, status = "source-resolution-required", document = summary, target = (object?)null,
                candidates = resolved.Candidates, diff = (object?)null, warnings = resolved.Warnings,
            });

        var existing = resolved.Source is null
            ? []
            : await db.CatalogObjects.AsNoTracking().Include(o => o.Columns).Where(o => o.SourceId == resolved.Source.Id).ToListAsync(ct);
        var diff = ImportDiff.Compute(doc, existing);
        var revision = resolved.Source?.Revision ?? 0;
        var preview = new ImportPreview(Guid.NewGuid(), doc, resolved.Match!, resolved.Source?.Id, revision, diff, time.GetUtcNow());
        store.Add(preview);

        return new(200, new
        {
            previewId = (Guid?)preview.Id,
            status = "ready",
            document = summary,
            target = new
            {
                sourceId = resolved.Source?.Id,
                displayName = resolved.Source?.DisplayName ?? doc.Source.DisplayName,
                match = resolved.Match,
                revision,
            },
            candidates = Array.Empty<SourceCandidate>(),
            diff = diff.ToResponse(),
            warnings = resolved.Warnings.Concat(diff.Warnings).Concat(doc.Scope.Warnings!).ToList(),
        });
    }

    private static PreviewOutcome Invalid(IReadOnlyList<ValidationIssue> issues) =>
        new(400, new { }, "invalid-document", "Document invalide.", issues);
}
