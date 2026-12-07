using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;

namespace DataDico.Features.Import;

public static class ChangeKinds
{
    public const string Added = "added";
    public const string Modified = "modified";
    public const string Retired = "retired";
    public const string Reactivated = "reactivated";
    public const string Unchanged = "unchanged";
}

public sealed record DiffItem(string Change, string Schema, string Name, string Kind, IReadOnlyList<string> Details);

public sealed record DiffCounts(int Added, int Modified, int Retired, int Reactivated, int Unchanged);

public sealed class DiffResult
{
    public const int MaxItems = 500;
    public required List<DiffItem> Items { get; init; }
    public required List<string> Warnings { get; init; }

    public DiffCounts Counts => new(Count(ChangeKinds.Added), Count(ChangeKinds.Modified), Count(ChangeKinds.Retired),
        Count(ChangeKinds.Reactivated), Count(ChangeKinds.Unchanged));

    public bool HasChanges => Items.Any(i => i.Change != ChangeKinds.Unchanged);

    private int Count(string change) => Items.Count(i => i.Change == change);

    public object ToResponse()
    {
        var changed = Items.Where(i => i.Change != ChangeKinds.Unchanged).ToList();
        var c = Counts;
        return new
        {
            added = c.Added, modified = c.Modified, retired = c.Retired, reactivated = c.Reactivated, unchanged = c.Unchanged,
            items = changed.Take(MaxItems).Select(i => new { change = i.Change, schema = i.Schema, name = i.Name, kind = i.Kind, details = i.Details }),
            truncated = changed.Count > MaxItems,
        };
    }
}

public static class ImportDiff
{
    public const string IncompleteWarning = "incomplete-snapshot-no-retirement";

    public static DiffResult Compute(SnapshotDocument doc, IReadOnlyCollection<CatalogObject> existing)
    {
        var byKey = existing.ToDictionary(o => (o.Schema, o.Name));
        var items = new List<DiffItem>();
        var seen = new HashSet<(string, string)>();

        foreach (var d in doc.Objects!)
        {
            var key = (d.Schema!, d.Name!);
            seen.Add(key);
            if (!byKey.TryGetValue(key, out var current))
            {
                items.Add(new(ChangeKinds.Added, d.Schema!, d.Name!, d.Kind!, []));
                continue;
            }
            var details = Compare(d, CatalogMapping.ToSnapshotObject(current));
            var change = current.Status == CatalogStatus.Retired ? ChangeKinds.Reactivated
                : details.Count > 0 ? ChangeKinds.Modified : ChangeKinds.Unchanged;
            items.Add(new(change, d.Schema!, d.Name!, d.Kind!, details));
        }

        var warnings = new List<string>();
        if (doc.Scope!.Complete)
        {
            var scope = doc.Scope.Schemas!.ToHashSet(StringComparer.Ordinal);
            foreach (var o in existing)
                if (o.Status == CatalogStatus.Active && scope.Contains(o.Schema) && !seen.Contains((o.Schema, o.Name)))
                    items.Add(new(ChangeKinds.Retired, o.Schema, o.Name, o.Kind, []));
        }
        else
            warnings.Add(IncompleteWarning);

        items.Sort((a, b) =>
        {
            var s = string.CompareOrdinal(a.Schema, b.Schema);
            return s != 0 ? s : string.CompareOrdinal(a.Name, b.Name);
        });
        return new DiffResult { Items = items, Warnings = warnings };
    }

    internal static List<string> Compare(SnapshotObject doc, SnapshotObject current)
    {
        var details = new List<string>();
        if (doc.Kind != current.Kind) details.Add("kind-changed");
        if (doc.Comment != current.Comment) details.Add("comment-changed");

        var docCols = doc.Columns!.ToDictionary(c => c.Name!, StringComparer.Ordinal);
        var curCols = current.Columns!.ToDictionary(c => c.Name!, StringComparer.Ordinal);
        foreach (var c in doc.Columns!)
        {
            if (!curCols.TryGetValue(c.Name!, out var cur)) details.Add($"column-added:{c.Name}");
            else if (SnapshotJson.ToCanonical(c) != SnapshotJson.ToCanonical(cur)) details.Add($"column-changed:{c.Name}");
        }
        foreach (var c in current.Columns!)
            if (!docCols.ContainsKey(c.Name!)) details.Add($"column-removed:{c.Name}");

        if (SnapshotJson.ToCanonical(doc.PrimaryKey) != SnapshotJson.ToCanonical(current.PrimaryKey))
            details.Add("primary-key-changed");
        CompareNamed(doc.UniqueConstraints!, current.UniqueConstraints!, k => k.Name, "unique-changed", details);
        CompareNamed(doc.ForeignKeys!, current.ForeignKeys!, k => k.Name, "foreign-key-changed", details);
        CompareNamed(doc.Indexes!, current.Indexes!, k => k.Name, "index-changed", details);
        return details;
    }

    private static void CompareNamed<T>(List<T> doc, List<T> current, Func<T, string?> name, string label, List<string> details)
    {
        var a = doc.GroupBy(x => name(x) ?? "").ToDictionary(g => g.Key, g => SnapshotJson.ToCanonical(g.ToList()), StringComparer.Ordinal);
        var b = current.GroupBy(x => name(x) ?? "").ToDictionary(g => g.Key, g => SnapshotJson.ToCanonical(g.ToList()), StringComparer.Ordinal);
        foreach (var k in a.Keys.Union(b.Keys).OrderBy(k => k, StringComparer.Ordinal))
            if (!a.TryGetValue(k, out var x) || !b.TryGetValue(k, out var y) || x != y)
                details.Add($"{label}:{k}");
    }
}
