using DataDico.Features.Import.ResolveSource;
using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;
using DataDico.Shared.Sync;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Features.Import.ApplyImport;

public sealed record ApplyOutcome(int Status, string? ErrorCode, string? ErrorMessage, object? Body,
    IDictionary<string, object?>? Extra = null);

public sealed class ApplyImportHandler(CatalogDbContext db, PreviewStore previews, RelationStatusService relationStatuses,
    TimeProvider time, ILogger<ApplyImportHandler> logger)
{
    public async Task<ApplyOutcome> HandleAsync(Guid previewId, long? requestedPreviewVersion, CancellationToken ct)
    {
        switch (previews.TryTake(previewId, requestedPreviewVersion, out var preview, out var versionChanged))
        {
            case PreviewTake.NotFound:
                return Error(404, "preview-not-found", "Apercu introuvable (expire ou abandonne).");
            case PreviewTake.AlreadyApplied:
                return Error(409, "preview-already-applied", "Cet apercu a deja ete applique.");
            case PreviewTake.Taken when versionChanged:
                return Error(409, "preview-changed", "L'apercu a change. Verifiez l'apercu courant.");
        }

        var doc = preview!.Document;
        var now = time.GetUtcNow();
        var connection = (SqliteConnection)db.Database.GetDbConnection();
        await connection.OpenAsync(ct);
        await using var tx = connection.BeginTransaction(false);
        await db.Database.UseTransactionAsync(tx, ct);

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
        var relations = created
            ? []
            : await db.BusinessRelations.Include(r => r.ColumnPairs).Where(r => r.SourceId == source.Id).ToListAsync(ct);
        var plan = ImportPlanner.Build(doc, source, existing, relations, preview.Resolutions, preview.Renames);
        var diff = plan.Diff;
        if (diff.RenameErrors.Count > 0)
            return Collision(diff.RenameErrors);
        if (preview.Match != Matches.Create && plan.Fingerprint != preview.Fingerprint)
            return Stale(preview, plan);

        var replacements = diff.AnnotationConflicts.Count(x => x.Choice == ResolutionChoices.Replace)
            + diff.RelationConflicts.Count(x => x.Choice == ResolutionChoices.Replace);
        if (!diff.HasChanges && diff.Annotations.Added == 0 && diff.Relations.Added == 0 && replacements == 0 && !created)
        {
            previews.MarkApplied(previewId);
            return new(200, null, null, Body("no-changes", source, diff));
        }

        if (doc.Kind == SnapshotDocument.EnrichedDictionaryKind)
            await ApplyEnrichedAsync(doc, diff, existing, source, relations, now, preview.Resolutions, ct);
        else
            ApplyChanges(doc, diff, existing, source, now);
        await relationStatuses.RecomputeForSourceAsync(source.Id, ct);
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
                    ApplyTechnicalObject(d, o);
                    foreach (var c in d.Columns!)
                    {
                        var col = new CatalogColumn();
                        ApplyTechnicalColumn(c, col);
                        o.Columns.Add(col);
                    }
                    db.CatalogObjects.Add(o);
                    break;
                }
                case ChangeKinds.Modified or ChangeKinds.Reactivated:
                {
                    var o = byKey[key];
                    var d = docByKey[key];
                    ApplyTechnicalObject(d, o);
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
                        ApplyTechnicalColumn(c, col);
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
                case ChangeKinds.Renamed:
                {
                    var o = existing.Single(x => x.Id == item.ObjectId);
                    var d = docByKey[key];
                    o.Schema = d.Schema!;
                    o.Name = d.Name!;
                    ApplyTechnicalObject(d, o);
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
                        ApplyTechnicalColumn(c, col);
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
            }
        }
    }

    private static void ApplyTechnicalObject(SnapshotObject from, CatalogObject to)
    {
        to.Kind = from.Kind!;
        to.NativeComment = from.Comment;
        to.PrimaryKeyJson = from.PrimaryKey is null ? null : SnapshotJson.ToCanonical(from.PrimaryKey);
        to.UniqueConstraintsJson = SnapshotJson.ToCanonical(from.UniqueConstraints ?? []);
        to.ForeignKeysJson = SnapshotJson.ToCanonical(from.ForeignKeys ?? []);
        to.IndexesJson = SnapshotJson.ToCanonical(from.Indexes ?? []);
    }

    private static void ApplyTechnicalColumn(SnapshotColumn from, CatalogColumn to)
    {
        to.Name = from.Name!;
        to.Ordinal = from.Ordinal;
        to.DataType = from.DataType!;
        to.NativeType = from.NativeType!;
        to.MaxLength = from.MaxLength;
        to.Precision = from.Precision;
        to.Scale = from.Scale;
        to.IsNullable = from.IsNullable;
        to.DefaultValue = from.DefaultValue;
        to.IsIdentity = from.IsIdentity;
        to.IsComputed = from.IsComputed;
        to.ComputedExpression = from.ComputedExpression;
        to.NativeComment = from.Comment;
    }

    private async Task ApplyEnrichedAsync(SnapshotDocument doc, DiffResult diff, List<CatalogObject> existing, Source source,
        List<BusinessRelationEntity> relations, DateTimeOffset now, IReadOnlyDictionary<string, string> resolutions,
        CancellationToken ct)
    {
        var byKey = existing.ToDictionary(o => (o.Schema, o.Name));
        var docByKey = doc.Objects!.ToDictionary(o => (o.Schema!, o.Name!));
        foreach (var item in diff.Items.Where(i => i.Change == ChangeKinds.Added))
        {
            var d = docByKey[(item.Schema, item.Name)];
            var o = new CatalogObject
            {
                Source = source, SourceId = source.Id, Schema = d.Schema!, Name = d.Name!, CreatedAt = now, UpdatedAt = now,
                Status = d.Status ?? CatalogStatus.Active,
                RetiredAt = d.Status == CatalogStatus.Retired ? doc.ExportedAt ?? now : null
            };
            CatalogMapping.CopyTechnical(d, o);
            foreach (var dc in d.Columns!)
            {
                var column = new CatalogColumn
                {
                    Status = dc.Status ?? CatalogStatus.Active,
                    RetiredAt = dc.Status == CatalogStatus.Retired ? doc.ExportedAt ?? now : null
                };
                CatalogMapping.CopyColumn(dc, column);
                o.Columns.Add(column);
            }
            db.CatalogObjects.Add(o);
            existing.Add(o);
            byKey[(o.Schema, o.Name)] = o;
        }

        var sourceConflict = diff.AnnotationConflicts.FirstOrDefault(x => x.Target.Type == "source");
        if (doc.Source?.Annotation is { } sourceAnnotation)
        {
            var action = AnnotationMerge.Compare(sourceAnnotation, source.DescriptionStatus, source.Description);
            if (action.Kind == "added" || sourceConflict?.Choice == ResolutionChoices.Replace)
                AnnotationMerge.Apply(sourceAnnotation, source, now);
        }
        foreach (var d in doc.Objects!)
        {
            var local = byKey[(d.Schema!, d.Name!)];
            var objectConflict = diff.AnnotationConflicts.FirstOrDefault(x =>
                x.Target.Type == "object" && x.Target.Schema == d.Schema && x.Target.Object == d.Name);
            if (d.Annotation is { } objectAnnotation)
            {
                var action = AnnotationMerge.Compare(objectAnnotation, local.DescriptionStatus, local.Description,
                    local.Domain, local.IsIgnored);
                if (action.Kind == "added" || objectConflict?.Choice == ResolutionChoices.Replace)
                {
                    AnnotationMerge.Apply(objectAnnotation, local, now);
                    local.UpdatedAt = now;
                }
            }
            foreach (var dc in d.Columns!)
            {
                var column = local.Columns.FirstOrDefault(c => c.Name == dc.Name);
                var columnConflict = diff.AnnotationConflicts.FirstOrDefault(x =>
                    x.Target.Type == "column" && x.Target.Schema == d.Schema && x.Target.Object == d.Name && x.Target.Column == dc.Name);
                if (column is not null && dc.Annotation is { } annotation)
                {
                    var values = column.EnumValues.Select(v => new EnumValueDocument { Value = v.Value, Label = v.Label }).ToList();
                    var action = AnnotationMerge.Compare(annotation, column.DescriptionStatus, column.Description, null,
                        column.IsSensitive, values);
                    if (action.Kind == "added" || columnConflict?.Choice == ResolutionChoices.Replace)
                        AnnotationMerge.Apply(annotation, column, now);
                }
            }
        }

        await db.SaveChangesAsync(ct);
        var localObjects = existing.ToDictionary(o => (o.Schema, o.Name));
        var relationsByKey = relations.ToDictionary(r => r.Key, StringComparer.Ordinal);
        var allObjects = localObjects.Values.ToDictionary(o => o.Id);
        var allColumns = localObjects.Values.SelectMany(o => o.Columns).ToDictionary(c => c.Id);
        var signatures = relations.Select(r => RelationMerge.Signature(r, allObjects, allColumns))
            .ToHashSet(StringComparer.Ordinal);
        foreach (var incoming in doc.Relations!)
        {
            if (relationsByKey.TryGetValue(incoming.Key!, out var existingRelation))
            {
                var conflict = diff.RelationConflicts.FirstOrDefault(x => x.Target.RelationKey == incoming.Key);
                if (conflict?.Choice != ResolutionChoices.Replace) continue;
                var relationFrom = localObjects[(incoming.From!.Schema!, incoming.From.Name!)];
                var relationTo = localObjects[(incoming.To!.Schema!, incoming.To.Name!)];
                var relationFromColumns = relationFrom.Columns.ToDictionary(c => c.Name, StringComparer.Ordinal);
                var relationToColumns = relationTo.Columns.ToDictionary(c => c.Name, StringComparer.Ordinal);
                existingRelation.FromObjectId = relationFrom.Id;
                existingRelation.ToObjectId = relationTo.Id;
                existingRelation.Name = incoming.Name;
                existingRelation.Description = incoming.Description!;
                existingRelation.ColumnPairs.Clear();
                existingRelation.ColumnPairs = incoming.ColumnPairs!.Select((p, i) => new BusinessRelationColumnEntity
                {
                    RelationId = existingRelation.Id, Ordinal = i + 1,
                    FromColumnId = relationFromColumns[p.From!].Id, ToColumnId = relationToColumns[p.To!].Id
                }).ToList();
                existingRelation.Version++;
                existingRelation.UpdateSignature();
                existingRelation.UpdatedAt = now;
                continue;
            }
            var signature = RelationMerge.Signature(incoming);
            if (signature is not null && signatures.Contains(signature)) continue;
            var from = localObjects[(incoming.From!.Schema!, incoming.From.Name!)];
            var to = localObjects[(incoming.To!.Schema!, incoming.To.Name!)];
            var fromColumns = from.Columns.ToDictionary(c => c.Name, StringComparer.Ordinal);
            var toColumns = to.Columns.ToDictionary(c => c.Name, StringComparer.Ordinal);
            var relation = new BusinessRelationEntity
            {
                Key = incoming.Key!, SourceId = source.Id, FromObjectId = from.Id, ToObjectId = to.Id,
                Name = incoming.Name, Description = incoming.Description!, CreatedAt = now, UpdatedAt = now
            };
            relation.ColumnPairs = incoming.ColumnPairs!.Select((p, i) => new BusinessRelationColumnEntity
            {
                Ordinal = i + 1, FromColumnId = fromColumns[p.From!].Id, ToColumnId = toColumns[p.To!].Id
            }).ToList();
            relation.UpdateSignature();
            db.BusinessRelations.Add(relation);
            signatures.Add(signature!);
        }
    }

    private static object Body(string result, Source source, DiffResult diff)
    {
        var c = diff.Counts;
        return new
        {
            result, sourceId = source.Id, revision = source.Revision,
            counts = new
            {
                added = c.Added, modified = c.Modified, retired = c.Retired, reactivated = c.Reactivated, unchanged = c.Unchanged,
                renamed = c.Renamed,
                relationsOrphaned = diff.RelationImpacts.Count(x => x.After == RelationStatus.Orphaned),
                relationsRevalidated = diff.RelationImpacts.Count(x => x.After == RelationStatus.Valid),
                annotationsReplaced = diff.AnnotationConflicts.Count(x => x.Choice == ResolutionChoices.Replace),
                annotationsKept = diff.AnnotationConflicts.Count(x => x.Choice == ResolutionChoices.KeepLocal),
            },
        };
    }

    private static ApplyOutcome Stale(ImportPreview? preview = null, ImportPlan? current = null)
    {
        var changed = preview is null || current is null
            ? []
            : current.FingerprintEntries.Where(x =>
                    !preview.FingerprintEntries.TryGetValue(x.Key, out var old) || old != x.Value)
                .Select(x => x.Key).Take(100).ToList();
        var reason = changed.Any(x => x.StartsWith("relation:", StringComparison.Ordinal)) ? "relation-changed"
            : changed.Any(x => x.StartsWith("annotation:", StringComparison.Ordinal)) ? "annotation-changed"
                : "revision-changed";
        var items = changed.Select(StaleTarget).Take(100).ToList();
        return new(409, "preview-stale", "Le catalogue a change depuis l'apercu : relancez la previsualisation.",
            null, new Dictionary<string, object?> { ["reason"] = reason, ["items"] = items });
    }

    private static object StaleTarget(string item)
    {
        if (item == "annotation:source" || item == "revision:source") return new { type = "source" };
        if (item.StartsWith("relation:", StringComparison.Ordinal))
            return new { type = "relation", relationKey = item["relation:".Length..] };
        if (item.StartsWith("annotation:o:", StringComparison.Ordinal))
        {
            var value = item["annotation:o:".Length..].Split('.', 2);
            return new { type = "object", schema = value[0], @object = value.Length > 1 ? value[1] : null };
        }
        if (item.StartsWith("annotation:c:", StringComparison.Ordinal))
        {
            var value = item["annotation:c:".Length..].Split('.', 3);
            return new { type = "column", schema = value.ElementAtOrDefault(0), @object = value.ElementAtOrDefault(1),
                column = value.ElementAtOrDefault(2) };
        }
        return new { type = "technical", id = item };
    }

    private static ApplyOutcome Error(int status, string code, string message) => new(status, code, message, null);
    private static ApplyOutcome Collision(IReadOnlyList<ValidationIssue> issues) =>
        new(409, "rename-collision", "Une collision de renommage est apparue pendant l'application.", null,
            new Dictionary<string, object?> { ["errors"] = issues.Select(i => new { path = i.Path, code = i.Code, message = i.Message }) });
}
