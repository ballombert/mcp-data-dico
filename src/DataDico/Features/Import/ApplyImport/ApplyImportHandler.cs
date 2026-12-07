using DataDico.Features.Import.ResolveSource;
using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Features.Import.ApplyImport;

public sealed record ApplyOutcome(int Status, string? ErrorCode, string? ErrorMessage, object? Body);

public sealed class ApplyImportHandler(CatalogDbContext db, PreviewStore previews, TimeProvider time, ILogger<ApplyImportHandler> logger)
{
    public async Task<ApplyOutcome> HandleAsync(Guid previewId, CancellationToken ct)
    {
        switch (previews.TryTake(previewId, out var preview))
        {
            case PreviewTake.NotFound:
                return Error(404, "preview-not-found", "Apercu introuvable (expire ou abandonne).");
            case PreviewTake.AlreadyApplied:
                return Error(409, "preview-already-applied", "Cet apercu a deja ete applique.");
        }

        var doc = preview!.Document;
        var now = time.GetUtcNow();
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        Source? source;
        var created = false;
        switch (preview.Match)
        {
            case Matches.Create:
                var key = doc.Source!.Key!;
                if (await db.Sources.AnyAsync(s => s.Key == key, ct) || await db.SourceAliases.AnyAsync(a => a.ExternalKey == key, ct))
                    return Stale();
                source = new Source
                {
                    Key = key, DisplayName = doc.Source.DisplayName!, Engine = doc.Source.Engine!, Database = doc.Source.Database,
                    CreatedAt = now, UpdatedAt = now,
                };
                db.Sources.Add(source);
                created = true;
                break;
            default:
                source = await db.Sources.FirstOrDefaultAsync(s => s.Id == preview.SourceId, ct);
                if (source is null || source.Revision != preview.Revision) return Stale();
                if (preview.Match == Matches.Associate)
                {
                    var externalKey = doc.Source!.Key!;
                    // Depuis l'apercu, la cle a pu devenir celle d'une source ou d'un alias : l'associer creerait un doublon.
                    if (await db.Sources.AnyAsync(s => s.Key == externalKey, ct)
                        || await db.SourceAliases.AnyAsync(a => a.ExternalKey == externalKey, ct))
                        return Stale();
                    db.SourceAliases.Add(new SourceAlias { SourceId = source.Id, ExternalKey = externalKey, CreatedAt = now });
                    created = true;
                }
                break;
        }

        var existing = created && preview.Match == Matches.Create
            ? []
            : await db.CatalogObjects.Include(o => o.Columns).Where(o => o.SourceId == source.Id).ToListAsync(ct);
        var diff = ImportDiff.Compute(doc, existing);

        if (!diff.HasChanges && !created)
        {
            previews.MarkApplied(previewId);
            return new(200, null, null, Body("no-changes", source, diff));
        }

        ApplyChanges(doc, diff, existing, source, now);
        source.Revision++;
        source.LastImportedAt = now;
        source.UpdatedAt = now;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Stale();
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.Sqlite.SqliteException { SqliteErrorCode: 19 })
        {
            return Stale();
        }

        // A partir d'ici le jeton de la requete n'est plus observe : l'import est valide ou n'existe pas.
        await tx.CommitAsync(CancellationToken.None);
        previews.MarkApplied(previewId);
        var counts = diff.Counts;
        logger.LogInformation("Import applique sur la source {SourceId} revision {Revision} : +{Added} ~{Modified} -{Retired} ^{Reactivated}",
            source.Id, source.Revision, counts.Added, counts.Modified, counts.Retired, counts.Reactivated);
        return new(200, null, null, Body("applied", source, diff));
    }

    private void ApplyChanges(SnapshotDocument doc, DiffResult diff, List<CatalogObject> existing, Source source, DateTimeOffset now)
    {
        var byKey = existing.ToDictionary(o => (o.Schema, o.Name));
        var docByKey = doc.Objects!.ToDictionary(o => (o.Schema!, o.Name!));

        foreach (var item in diff.Items)
        {
            var key = (item.Schema, item.Name);
            switch (item.Change)
            {
                case ChangeKinds.Added:
                {
                    var d = docByKey[key];
                    var o = new CatalogObject { Source = source, SourceId = source.Id, Schema = d.Schema!, Name = d.Name!, CreatedAt = now, UpdatedAt = now };
                    CatalogMapping.CopyTechnical(d, o);
                    foreach (var c in d.Columns!)
                    {
                        var col = new CatalogColumn();
                        CatalogMapping.CopyColumn(c, col);
                        o.Columns.Add(col);
                    }
                    db.CatalogObjects.Add(o);
                    break;
                }
                case ChangeKinds.Modified or ChangeKinds.Reactivated:
                {
                    var o = byKey[key];
                    var d = docByKey[key];
                    CatalogMapping.CopyTechnical(d, o);
                    o.Status = CatalogStatus.Active;
                    o.RetiredAt = null;
                    o.UpdatedAt = now;
                    var cols = o.Columns.ToDictionary(c => c.Name, StringComparer.Ordinal);
                    var docCols = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var c in d.Columns!)
                    {
                        docCols.Add(c.Name!);
                        if (!cols.TryGetValue(c.Name!, out var col))
                        {
                            col = new CatalogColumn();
                            o.Columns.Add(col);
                        }
                        CatalogMapping.CopyColumn(c, col);
                        col.Status = CatalogStatus.Active;
                        col.RetiredAt = null;
                    }
                    foreach (var col in o.Columns.Where(c => c.Status == CatalogStatus.Active && !docCols.Contains(c.Name)))
                    {
                        col.Status = CatalogStatus.Retired;
                        col.RetiredAt = now;
                    }
                    break;
                }
                case ChangeKinds.Retired:
                {
                    var o = byKey[key];
                    o.Status = CatalogStatus.Retired;
                    o.RetiredAt = now;
                    o.UpdatedAt = now;
                    break;
                }
            }
        }
    }

    private static object Body(string result, Source source, DiffResult diff)
    {
        var c = diff.Counts;
        return new
        {
            result, sourceId = source.Id, revision = source.Revision,
            counts = new { added = c.Added, modified = c.Modified, retired = c.Retired, reactivated = c.Reactivated, unchanged = c.Unchanged },
        };
    }

    private static ApplyOutcome Stale() =>
        Error(409, "preview-stale", "Le catalogue a change depuis l'apercu : relancez la previsualisation.");

    private static ApplyOutcome Error(int status, string code, string message) => new(status, code, message, null);
}
