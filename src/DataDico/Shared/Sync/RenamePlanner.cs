using DataDico.Shared.Catalog;
using DataDico.Shared.Catalog.Annotations;
using DataDico.Shared.Contract;

namespace DataDico.Shared.Sync;

public sealed record RenameAssociation(long FromObjectId, string Schema, string Name);

public static class RenamePlanner
{
    public static DiffResult Project(SnapshotDocument doc, IReadOnlyCollection<CatalogObject> objects, DiffResult diff,
        IReadOnlyList<RenameAssociation> renames)
    {
        diff.RenameCandidates = Candidates(doc, objects, diff);
        if (renames.Count == 0) return diff;

        var errors = Validate(doc, objects, diff, renames);
        diff.RenameErrors.AddRange(errors);
        if (errors.Count > 0) return diff;

        var byId = objects.ToDictionary(o => o.Id);
        var mappings = renames.Select((r, index) => (Item: r, Index: index, Source: byId[r.FromObjectId])).ToList();
        foreach (var mapping in mappings.OrderByDescending(m => m.Index))
        {
            var rename = mapping.Item;
            var source = mapping.Source;
            var target = doc.Objects!.Single(o => o.Schema == rename.Schema && o.Name == rename.Name);
            var sourceItem = diff.Items.FirstOrDefault(i =>
                i.Change == ChangeKinds.Retired && i.Schema == source.Schema && i.Name == source.Name);
            diff.Items.Remove(sourceItem!);
            var targetItem = diff.Items.FirstOrDefault(i =>
                i.Change == ChangeKinds.Added && i.Schema == target.Schema && i.Name == target.Name);
            diff.Items.Remove(targetItem!);

            var incomingNames = target.Columns!.Select(c => c.Name!).ToHashSet(StringComparer.Ordinal);
            var activeLocalNames = source.Columns.Where(c => c.Status == CatalogStatus.Active).Select(c => c.Name)
                .ToHashSet(StringComparer.Ordinal);
            var counts = new ColumnCounts(
                incomingNames.Count(activeLocalNames.Contains),
                incomingNames.Count(n => !activeLocalNames.Contains(n)),
                activeLocalNames.Count(n => !incomingNames.Contains(n)));
            var details = ImportDiff.Compare(target, CatalogMapping.ToSnapshotObject(source));
            diff.Items.Add(new(ChangeKinds.Renamed, target.Schema!, target.Name!, target.Kind!, details)
            {
                ObjectId = source.Id,
                From = new(source.Schema, source.Name),
                Annotated = IsAnnotated(source) || source.Columns.Any(IsAnnotated),
                Changes = ImportDiff.CompareChanges(target, source),
                Columns = counts,
            });
        }
        diff.Items.Sort((a, b) => string.CompareOrdinal(a.Schema, b.Schema) is var s && s != 0
            ? s : string.CompareOrdinal(a.Name, b.Name));
        return diff;
    }

    public static List<ValidationIssue> Validate(SnapshotDocument doc, IReadOnlyCollection<CatalogObject> objects,
        DiffResult diff, IReadOnlyList<RenameAssociation> renames)
    {
        var errors = new List<ValidationIssue>();
        var byId = objects.ToDictionary(o => o.Id);
        var retired = diff.Items.Where(i => i.Change == ChangeKinds.Retired)
            .Select(i => (i.Schema, i.Name)).ToHashSet();
        var added = diff.Items.Where(i => i.Change == ChangeKinds.Added)
            .Select(i => (i.Schema, i.Name)).ToHashSet();
        var existing = objects.Select(o => (o.Schema, o.Name)).ToHashSet();
        var duplicateSources = renames.GroupBy(r => r.FromObjectId).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        var duplicateTargets = renames.GroupBy(r => (r.Schema, r.Name)).Where(g => g.Count() > 1)
            .Select(g => g.Key).ToHashSet();

        for (var i = 0; i < renames.Count; i++)
        {
            var rename = renames[i];
            var path = $"items[{i}]";
            if (!byId.TryGetValue(rename.FromObjectId, out var source))
                Add(path + ".fromObjectId", "rename-source-not-found", "Objet source inconnu ou d'une autre source.");
            else if (source.Status != CatalogStatus.Retired && !retired.Contains((source.Schema, source.Name)))
                Add(path + ".fromObjectId", "rename-source-absent",
                    "L'objet source n'est ni retire ni candidat au retrait dans cet apercu.");

            if (existing.Contains((rename.Schema, rename.Name)))
                Add(path + ".to", "rename-target-exists", "L'identite cible existe deja dans le catalogue.");
            else if (!added.Contains((rename.Schema, rename.Name)))
                Add(path + ".to", "rename-target-not-added", "La cible n'est pas un objet ajoute du document.");

            if (duplicateSources.Contains(rename.FromObjectId))
                Add(path + ".fromObjectId", "rename-duplicate-source", "Objet source associe plusieurs fois.");
            if (duplicateTargets.Contains((rename.Schema, rename.Name)))
                Add(path + ".to", "rename-duplicate-target", "Cible associee plusieurs fois.");
        }
        return errors;

        void Add(string p, string code, string message) => errors.Add(new(p, code, message));
    }

    private static RenameCandidates Candidates(SnapshotDocument doc, IReadOnlyCollection<CatalogObject> objects,
        DiffResult diff)
    {
        var retired = diff.Items.Where(i => i.Change == ChangeKinds.Retired)
            .Select(i => (i.Schema, i.Name)).ToHashSet();
        var from = objects.Where(o => o.Status == CatalogStatus.Retired || retired.Contains((o.Schema, o.Name)))
            .OrderBy(o => o.Schema, StringComparer.Ordinal).ThenBy(o => o.Name, StringComparer.Ordinal)
            .Select(o => new RenameCandidate(o.Id, o.Schema, o.Name, o.Kind)).ToList();
        var added = diff.Items.Where(i => i.Change == ChangeKinds.Added)
            .Select(i => (i.Schema, i.Name)).ToHashSet();
        var to = doc.Objects!.Where(o => added.Contains((o.Schema!, o.Name!)))
            .OrderBy(o => o.Schema, StringComparer.Ordinal).ThenBy(o => o.Name, StringComparer.Ordinal)
            .Select(o => new RenameCandidate(null, o.Schema!, o.Name!, o.Kind!)).ToList();
        return new(from, to);
    }

    private static bool IsAnnotated(CatalogObject value) =>
        new AnnotationState(value.DescriptionStatus, value.Description, value.Domain, value.IsIgnored).IsEmpty is false;
    private static bool IsAnnotated(CatalogColumn value) =>
        new AnnotationState(value.DescriptionStatus, value.Description, IsSensitive: value.IsSensitive,
            EnumValues: value.EnumValues).IsEmpty is false;
}
