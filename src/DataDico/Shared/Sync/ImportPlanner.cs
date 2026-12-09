using System.Security.Cryptography;
using System.Text;
using DataDico.Shared.Catalog;
using DataDico.Shared.Catalog.Annotations;
using DataDico.Shared.Contract;

namespace DataDico.Shared.Sync;

public static class ImportPlanner
{
    public static ImportPlan Build(SnapshotDocument doc, Source? source, IReadOnlyCollection<CatalogObject> objects,
        IReadOnlyCollection<BusinessRelationEntity> relations, IReadOnlyDictionary<string, string>? resolutions = null,
        IReadOnlyList<RenameAssociation>? renames = null)
    {
        var enriched = doc.Kind == SnapshotDocument.EnrichedDictionaryKind;
        var technical = enriched ? TechnicalDiff(doc, objects, source?.Id) : ImportDiff.Compute(doc, objects, source?.Id);
        var conflicts = enriched
            ? MergeAnnotations(doc, objects, source, resolutions)
            : ([], 0, 0, 0);
        var relationMerge = enriched
            ? MergeRelations(doc, objects, relations, resolutions)
            : ([], 0, 0);
        var entries = FingerprintEntries(doc, source, objects, relations, enriched);
        var diff = new DiffResult
        {
            Items = technical.Items,
            Warnings = technical.Warnings.Concat(doc.Scope!.Warnings ?? []).Distinct(StringComparer.Ordinal).ToList(),
            Annotations = new(conflicts.Item2, conflicts.Item3, conflicts.Item1.Count, conflicts.Item4),
            Relations = new(relationMerge.Item2, relationMerge.Item3, relationMerge.Item1.Count, 0),
            Retirement = enriched ? EnrichedRetirement(doc, objects, source?.Id) : technical.Retirement,
            AnnotationConflicts = conflicts.Item1,
            RelationConflicts = relationMerge.Item1,
        };
        RenamePlanner.Project(doc, objects, diff, renames ?? []);
        if (!enriched) ProjectRelationChanges(doc, objects, relations, diff);
        var choices = conflicts.Item1.Concat(relationMerge.Item1).ToDictionary(x => x.Id, x => x.Choice, StringComparer.Ordinal);
        var fingerprint = diff.RenameErrors.Count == 0
            ? Fingerprint(entries, diff.Items, choices)
            : Fingerprint(entries, technical.Items, choices);
        return new(diff, fingerprint, entries);
    }

    private static void ProjectRelationChanges(SnapshotDocument doc, IReadOnlyCollection<CatalogObject> objects,
        IReadOnlyCollection<BusinessRelationEntity> relations, DiffResult diff)
    {
        if (relations.Count == 0) return;
        var futureObjects = objects.ToDictionary(o => o.Id, o => new CatalogObject
        {
            Id = o.Id, Schema = o.Schema, Name = o.Name, Status = o.Status,
        });
        var futureColumns = objects.SelectMany(o => o.Columns).ToDictionary(c => c.Id, c => new CatalogColumn
        {
            Id = c.Id, ObjectId = c.ObjectId, Name = c.Name, Status = c.Status,
        });
        var byIdentity = objects.ToDictionary(o => (o.Schema, o.Name));
        foreach (var item in diff.Items.Where(x => x.Change is ChangeKinds.Retired or ChangeKinds.Reactivated))
            if (byIdentity.TryGetValue((item.Schema, item.Name), out var current))
                futureObjects[current.Id].Status = item.Change == ChangeKinds.Retired
                    ? CatalogStatus.Retired : CatalogStatus.Active;
        foreach (var incoming in doc.Objects!)
        {
            var rename = diff.Items.FirstOrDefault(i => i.Change == ChangeKinds.Renamed
                && i.Schema == incoming.Schema && i.Name == incoming.Name);
            CatalogObject? current;
            if (rename is not null) current = objects.Single(o => o.Id == rename.ObjectId);
            else if (!byIdentity.TryGetValue((incoming.Schema!, incoming.Name!), out current)) continue;
            if (rename is not null)
            {
                futureObjects[current.Id].Schema = incoming.Schema!;
                futureObjects[current.Id].Name = incoming.Name!;
            }
            futureObjects[current.Id].Status = CatalogStatus.Active;
            var names = incoming.Columns!.Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
            foreach (var column in current.Columns)
                futureColumns[column.Id].Status = names.Contains(column.Name) ? CatalogStatus.Active : CatalogStatus.Retired;
        }
        var relatedCounts = new Dictionary<(string Schema, string Name), int>();
        foreach (var relation in relations)
        {
            foreach (var renamed in diff.Items.Where(i => i.Change == ChangeKinds.Renamed &&
                         (relation.FromObjectId == i.ObjectId || relation.ToObjectId == i.ObjectId)))
                relatedCounts[(renamed.Schema, renamed.Name)] =
                    relatedCounts.GetValueOrDefault((renamed.Schema, renamed.Name)) + 1;
            var projected = RelationStatusService.Evaluate(relation, futureObjects, futureColumns, futureObjects);
            if (relation.Status == projected.Status) continue;
            diff.RelationImpacts.Add(new(relation.Id, relation.Key, relation.Name, relation.Status,
                projected.Status, projected.Reasons));
            foreach (var id in new[] { relation.FromObjectId, relation.ToObjectId }.Distinct())
            {
                if (diff.Items.Any(i => i.Change == ChangeKinds.Renamed && i.ObjectId == id)) continue;
                relatedCounts[(futureObjects[id].Schema, futureObjects[id].Name)] =
                    relatedCounts.GetValueOrDefault((futureObjects[id].Schema, futureObjects[id].Name)) + 1;
            }
        }
        diff.RelationImpacts.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
        for (var i = 0; i < diff.Items.Count; i++)
        {
            var item = diff.Items[i];
            if (item.Change is ChangeKinds.Retired or ChangeKinds.Reactivated or ChangeKinds.Renamed)
                diff.Items[i] = item with { RelationCount = relatedCounts.GetValueOrDefault((item.Schema, item.Name)) };
        }
    }

    private static DiffResult TechnicalDiff(SnapshotDocument doc, IReadOnlyCollection<CatalogObject> objects,
        Guid? targetSourceId)
    {
        var sourceObjects = targetSourceId is { } sourceId
            ? objects.Where(o => o.SourceId == sourceId).ToList()
            : objects.ToList();
        var byKey = sourceObjects.ToDictionary(o => (o.Schema, o.Name));
        var items = new List<DiffItem>();
        foreach (var d in doc.Objects!)
        {
            if (!byKey.TryGetValue((d.Schema!, d.Name!), out var current))
                items.Add(new(ChangeKinds.Added, d.Schema!, d.Name!, d.Kind!, []));
            else
                items.Add(new(ChangeKinds.Unchanged, d.Schema!, d.Name!, d.Kind!,
                    ImportDiff.Compare(TechnicalOnly(d), CatalogMapping.ToSnapshotObject(current))
                        .Select(x => $"technical-mismatch:{x}").ToArray()));
        }
        items.Sort((a, b) => string.CompareOrdinal(a.Schema, b.Schema) is var s && s != 0 ? s : string.CompareOrdinal(a.Name, b.Name));
        return new DiffResult { Items = items, Warnings = [] };
    }

    private static ImportSection EnrichedRetirement(SnapshotDocument doc, IReadOnlyCollection<CatalogObject> objects,
        Guid? targetSourceId)
    {
        var present = doc.Objects!.Select(o => (o.Schema!, o.Name!)).ToHashSet();
        var scope = doc.Scope!.Schemas!.ToHashSet(StringComparer.Ordinal);
        var absentNotRetired = objects.Where(o =>
                (targetSourceId is null || o.SourceId == targetSourceId)
                && scope.Contains(o.Schema)
                && !present.Contains((o.Schema, o.Name))
                && RetirementPolicy.Decide(doc, o, false, targetSourceId: targetSourceId).ShouldCountAsAbsent)
            .Count();
        return new(0, 0, absentNotRetired, 0, false, "enriched-dictionary")
        {
            Warnings = (doc.Scope.Warnings ?? []).Distinct(StringComparer.Ordinal).ToList(),
        };
    }

    private static (List<ConflictItem>, int Added, int Unchanged, int TargetMissing) MergeAnnotations(
        SnapshotDocument doc, IReadOnlyCollection<CatalogObject> objects, Source? source,
        IReadOnlyDictionary<string, string>? resolutions)
    {
        var result = new List<ConflictItem>();
        int added = 0, unchanged = 0, missing = 0;
        void Add(string type, string? schema, string? obj, string? column, object local, SourceAnnotation incoming,
            AnnotationAction action)
        {
            if (action.Kind == "added") added++;
            else if (action.Kind == "unchanged") unchanged++;
            else
            {
                var target = new ConflictTarget(type, schema, obj, column);
                var id = ConflictId(target);
                result.Add(new(id, target, local, incoming, action.Differences,
                    resolutions?.GetValueOrDefault(id) ?? ResolutionChoices.KeepLocal));
            }
        }

        if (doc.Source!.Annotation is { } sourceIncoming)
            Add("source", null, null, null, source is null ? new { } : AnnotationMerge.Local(source), sourceIncoming,
                source is null
                    ? new(AnnotationMerge.IsEmpty(sourceIncoming) ? "unchanged" : "added", !AnnotationMerge.IsEmpty(sourceIncoming), [])
                    : AnnotationMerge.Compare(sourceIncoming, source.DescriptionStatus, source.Description));
        var byKey = objects.ToDictionary(o => (o.Schema, o.Name));
        foreach (var d in doc.Objects!)
        {
            byKey.TryGetValue((d.Schema!, d.Name!), out var current);
            if (d.Annotation is { } objectIncoming)
                Add("object", d.Schema, d.Name, null, current is null ? new { } : AnnotationMerge.Local(current), objectIncoming,
                    current is null
                        ? new(AnnotationMerge.IsEmpty(objectIncoming) ? "unchanged" : "added", !AnnotationMerge.IsEmpty(objectIncoming), [])
                        : AnnotationMerge.Compare(objectIncoming, current.DescriptionStatus, current.Description, current.Domain, current.IsIgnored));
            foreach (var c in d.Columns!)
            {
                if (c.Annotation is null) continue;
                var localColumn = current?.Columns.FirstOrDefault(x => x.Name == c.Name);
                if (current is not null && localColumn is null)
                {
                    missing++;
                    continue;
                }
                Add("column", d.Schema, d.Name, c.Name, localColumn is null ? new { } : AnnotationMerge.Local(localColumn), c.Annotation,
                    localColumn is null
                        ? new(AnnotationMerge.IsEmpty(c.Annotation) ? "unchanged" : "added", !AnnotationMerge.IsEmpty(c.Annotation), [])
                        : AnnotationMerge.Compare(c.Annotation, localColumn.DescriptionStatus, localColumn.Description, null,
                            localColumn.IsSensitive, localColumn.EnumValues.Select(v => new EnumValueDocument { Value = v.Value, Label = v.Label }).ToList()));
            }
        }
        result.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
        return (result, added, unchanged, missing);
    }

    private static (List<ConflictItem>, int Added, int Unchanged) MergeRelations(SnapshotDocument doc,
        IReadOnlyCollection<CatalogObject> objects, IReadOnlyCollection<BusinessRelationEntity> relations,
        IReadOnlyDictionary<string, string>? resolutions)
    {
        var objectById = objects.ToDictionary(o => o.Id);
        var columnById = objects.SelectMany(o => o.Columns).ToDictionary(c => c.Id);
        var byKey = relations.ToDictionary(r => r.Key, StringComparer.Ordinal);
        var signatures = relations.Select(r => RelationMerge.Signature(r, objectById, columnById)).ToHashSet(StringComparer.Ordinal);
        var result = new List<ConflictItem>();
        int added = 0, unchanged = 0;
        foreach (var incoming in doc.Relations!)
        {
            if (byKey.TryGetValue(incoming.Key!, out var current))
            {
                var differences = RelationMerge.Differences(incoming, current, objectById, columnById);
                if (differences.Count == 0) unchanged++;
                else
                {
                    var target = new ConflictTarget("relation", RelationKey: incoming.Key);
                    var id = ConflictId(target);
                    result.Add(new(id, target, RelationMerge.Snapshot(current, objectById, columnById),
                        RelationMerge.Snapshot(incoming), differences, resolutions?.GetValueOrDefault(id) ?? ResolutionChoices.KeepLocal));
                }
            }
            else if (signatures.Contains(RelationMerge.Signature(incoming) ?? "")) unchanged++;
            else added++;
        }
        result.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
        return (result, added, unchanged);
    }

    internal static string ConflictId(ConflictTarget target) =>
        "c" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(SnapshotJson.ToCanonical(target)))).ToLowerInvariant()[..16];

    public static ConflictItem? FindConflict(ImportPlan plan, string id) =>
        plan.Diff.AnnotationConflicts.Concat(plan.Diff.RelationConflicts).FirstOrDefault(x => x.Id == id);

    internal static bool RelationEquivalent(DictionaryRelation incoming, BusinessRelationEntity current,
        IReadOnlyDictionary<long, CatalogObject> objects, IReadOnlyDictionary<long, CatalogColumn> columns) =>
        RelationMerge.Differences(incoming, current, objects, columns).Count == 0;

    private static SnapshotObject TechnicalOnly(SnapshotObject d) => new()
    {
        Schema = d.Schema, Name = d.Name, Kind = d.Kind, Comment = d.Comment,
        Columns = d.Columns!.Select(c => new SnapshotColumn
        {
            Name = c.Name, Ordinal = c.Ordinal, DataType = c.DataType, NativeType = c.NativeType,
            MaxLength = c.MaxLength, Precision = c.Precision, Scale = c.Scale, IsNullable = c.IsNullable,
            DefaultValue = c.DefaultValue, IsIdentity = c.IsIdentity, IsComputed = c.IsComputed,
            ComputedExpression = c.ComputedExpression, Comment = c.Comment,
        }).ToList(), PrimaryKey = d.PrimaryKey, UniqueConstraints = d.UniqueConstraints,
        ForeignKeys = d.ForeignKeys, Indexes = d.Indexes,
    };

    private static Dictionary<string, string> FingerprintEntries(SnapshotDocument doc, Source? source,
        IReadOnlyCollection<CatalogObject> objects, IReadOnlyCollection<BusinessRelationEntity> relations, bool enriched)
    {
        var entries = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["revision:source"] = (source?.Revision ?? 0).ToString(),
        };
        if (!enriched)
        {
            foreach (var o in objects) entries[$"technical:o:{o.Id}"] = o.UpdatedAt.ToUnixTimeMilliseconds().ToString();
            foreach (var relation in relations)
                entries[$"relation:{relation.Key}"] = $"{relation.Version}:{relation.Status}:{relation.OrphanReasonsJson}";
            return entries;
        }
        var byKey = objects.ToDictionary(o => (o.Schema, o.Name));
        if (source is not null && doc.Source?.Annotation is not null)
        {
            var action = AnnotationMerge.Compare(doc.Source.Annotation, source.DescriptionStatus, source.Description);
            if (action.Kind is "added" or "conflict")
                entries["annotation:source"] = source.AnnotationVersion.ToString();
        }
        foreach (var d in doc.Objects!)
        {
            if (!byKey.TryGetValue((d.Schema!, d.Name!), out var o)) continue;
            if (d.Annotation is not null &&
                AnnotationMerge.Compare(d.Annotation, o.DescriptionStatus, o.Description, o.Domain, o.IsIgnored)
                    .Kind is "added" or "conflict")
                entries[$"annotation:o:{o.Schema}.{o.Name}"] = o.AnnotationVersion.ToString();
            foreach (var dc in d.Columns!)
            {
                if (dc.Annotation is null) continue;
                if (o.Columns.FirstOrDefault(c => c.Name == dc.Name) is { } column)
                {
                    var action = AnnotationMerge.Compare(dc.Annotation, column.DescriptionStatus, column.Description, null,
                        column.IsSensitive, column.EnumValues.Select(v => new EnumValueDocument
                            { Value = v.Value, Label = v.Label }).ToList());
                    if (action.Kind is "added" or "conflict")
                        entries[$"annotation:c:{o.Schema}.{o.Name}.{column.Name}"] = column.AnnotationVersion.ToString();
                }
            }
        }
        var objectById = objects.ToDictionary(o => o.Id);
        var columnById = objects.SelectMany(o => o.Columns).ToDictionary(c => c.Id);
        var relationByKey = relations.ToDictionary(r => r.Key, StringComparer.Ordinal);
        foreach (var incoming in doc.Relations!)
            if (incoming.Key is not null && relationByKey.TryGetValue(incoming.Key, out var relation) &&
                RelationMerge.Differences(incoming, relation, objectById, columnById).Count > 0)
                entries[$"relation:{relation.Key}"] = relation.Version.ToString();
        return entries;
    }

    public static string Fingerprint(IReadOnlyDictionary<string, string> entries, IReadOnlyList<DiffItem> items,
        IReadOnlyDictionary<string, string> choices) =>
        Fingerprint(entries, SnapshotJson.ToCanonical(items), SnapshotJson.ToCanonical(choices));

    private static string Fingerprint(IReadOnlyDictionary<string, string> entries, string diff, string choices)
    {
        var text = string.Join('\n', entries.OrderBy(x => x.Key).Select(x => $"{x.Key}={x.Value}")) + "\n" + diff + "\n" + choices;
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}
