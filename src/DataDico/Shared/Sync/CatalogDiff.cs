using DataDico.Shared.Catalog;
using DataDico.Shared.Catalog.Annotations;
using DataDico.Shared.Contract;

namespace DataDico.Shared.Sync;

public static class ChangeKinds
{
    public const string Added = "added";
    public const string Modified = "modified";
    public const string Retired = "retired";
    public const string Reactivated = "reactivated";
    public const string Unchanged = "unchanged";
    public const string Renamed = "renamed";
}

public sealed record DiffItem(string Change, string Schema, string Name, string Kind, IReadOnlyList<string> Details)
{
    public long? ObjectId { get; init; }
    public ObjectIdentity? From { get; init; }
    public bool Annotated { get; init; }
    public IReadOnlyList<StructuredChange> Changes { get; init; } = [];
    public int RelationCount { get; init; }
    public ColumnCounts? Columns { get; init; }
}
public sealed record ObjectIdentity(string Schema, string Name);
public sealed record RenameCandidate(long? ObjectId, string Schema, string Name, string Kind);
public sealed record RenameCandidates(IReadOnlyList<RenameCandidate> From, IReadOnlyList<RenameCandidate> To);
public sealed record ColumnCounts(int Kept, int Added, int Retired);
public sealed record StructuredChange(string Code, string? Column, string? Before, string? After, bool Annotated,
    bool Truncated = false);
public sealed record DiffCounts(int Added, int Modified, int Retired, int Reactivated, int Unchanged, int Renamed);
public sealed record RelationImpact(Guid Id, string Key, string? Name, string Before, string After,
    IReadOnlyList<string> Reasons);

public sealed class DiffResult
{
    public const int MaxItems = 500;
    public required List<DiffItem> Items { get; init; }
    public required List<string> Warnings { get; init; }
    public ImportSection Annotations { get; init; } = ImportSection.Empty;
    public ImportSection Relations { get; init; } = ImportSection.Empty;
    public ImportSection Retirement { get; init; } = ImportSection.Empty;
    public List<ConflictItem> AnnotationConflicts { get; set; } = [];
    public List<ConflictItem> RelationConflicts { get; set; } = [];
    public List<RelationImpact> RelationImpacts { get; set; } = [];
    public List<ValidationIssue> RenameErrors { get; set; } = [];
    public RenameCandidates RenameCandidates { get; set; } = new([], []);

    public DiffCounts Counts => new(Count(ChangeKinds.Added), Count(ChangeKinds.Modified), Count(ChangeKinds.Retired),
        Count(ChangeKinds.Reactivated), Count(ChangeKinds.Unchanged), Count(ChangeKinds.Renamed));
    public bool HasChanges => Items.Any(i => i.Change != ChangeKinds.Unchanged);
    private int Count(string change) => Items.Count(i => i.Change == change);

    public object ToResponse()
    {
        var changed = Items.Where(i => i.Change != ChangeKinds.Unchanged).ToList();
        var c = Counts;
        return new
        {
            added = c.Added, modified = c.Modified, retired = c.Retired, reactivated = c.Reactivated, unchanged = c.Unchanged,
            renamed = c.Renamed,
            items = changed.Take(MaxItems).Select(i => new
            {
                change = i.Change, objectId = i.ObjectId, from = i.From, schema = i.Schema, name = i.Name,
                kind = i.Kind, details = i.Details, columns = i.Columns,
                annotated = i.Annotated, changes = i.Changes, relationCount = i.RelationCount,
                relationsImpacted = i.RelationCount,
            }),
            truncated = changed.Count > MaxItems,
            annotations = Annotations.ToResponse(AnnotationConflicts), relations = Relations.ToResponse(RelationConflicts, RelationImpacts),
            retirement = new
            {
                applied = Retirement.Applied, reason = Retirement.Reason, absentNotRetired = Retirement.Conflicts,
                warnings = Retirement.Warnings,
            },
            renameCandidates = new { from = RenameCandidates.From, to = RenameCandidates.To },
        };
    }
}

public sealed record ImportSection(int Added, int Unchanged, int Conflicts, int TargetMissing, bool Applied = false,
    string? Reason = null)
{
    public IReadOnlyList<string> Warnings { get; init; } = [];
    public static ImportSection Empty => new(0, 0, 0, 0);
    public object ToResponse(IReadOnlyList<ConflictItem>? items = null, IReadOnlyList<RelationImpact>? impacted = null) => new
    {
        added = Added, unchanged = Unchanged, conflicts = Conflicts, targetMissing = TargetMissing,
        orphaned = impacted?.Count(x => x.After == RelationStatus.Orphaned) ?? 0,
        impacted = impacted?.Take(500) ?? [], items = items ?? [], truncated = (impacted?.Count ?? 0) > 500,
    };
}

public static class ImportDiff
{
    public const int MaxItems = 500;
    public const string IncompleteWarning = "incomplete-snapshot-no-retirement";

    public static DiffResult Compute(SnapshotDocument doc, IReadOnlyCollection<CatalogObject> existing,
        Guid? targetSourceId = null)
    {
        var sourceObjects = targetSourceId is { } sourceId
            ? existing.Where(o => o.SourceId == sourceId).ToList()
            : existing.ToList();
        var byKey = sourceObjects.ToDictionary(o => (o.Schema, o.Name));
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
            var changes = CompareChanges(d, current);
            var decision = RetirementPolicy.Decide(doc, current, true);
            items.Add(new(decision.Action == RetirementActions.Reactivate ? ChangeKinds.Reactivated
                    : details.Count > 0 ? ChangeKinds.Modified : ChangeKinds.Unchanged,
                d.Schema!, d.Name!, d.Kind!, details)
            {
                Annotated = decision.Action == RetirementActions.Reactivate
                    ? IsAnnotated(current) || current.Columns.Any(IsAnnotated)
                    : changes.Any(c => c.Annotated),
                Changes = changes,
            });
        }
        var warnings = new List<string>();
        var absentNotRetired = 0;
        var scope = doc.Scope!.Schemas!.ToHashSet(StringComparer.Ordinal);
        var populatedSchemas = doc.Objects!.Select(o => o.Schema!).ToHashSet(StringComparer.Ordinal);
        foreach (var o in sourceObjects)
        {
            if (seen.Contains((o.Schema, o.Name)) || !scope.Contains(o.Schema)) continue;
            var decision = RetirementPolicy.Decide(doc, o, false);
            if (decision.Action == RetirementActions.Retire)
                items.Add(new(ChangeKinds.Retired, o.Schema, o.Name, o.Kind, [])
                {
                    Annotated = IsAnnotated(o) || o.Columns.Any(IsAnnotated),
                });
            else if (decision.ShouldCountAsAbsent) absentNotRetired++;
        }
        if (!doc.Scope.Complete) warnings.Add(IncompleteWarning);
        var retirementWarnings = (doc.Scope.Warnings ?? []).ToList();
        if (doc.Scope.Complete)
            retirementWarnings.AddRange(scope.Where(schema => !populatedSchemas.Contains(schema))
                .OrderBy(x => x, StringComparer.Ordinal).Select(schema => $"schema-emptied:{schema}"));
        retirementWarnings = retirementWarnings.Distinct(StringComparer.Ordinal).ToList();
        warnings.AddRange(retirementWarnings);
        items.Sort((a, b) => string.CompareOrdinal(a.Schema, b.Schema) is var s && s != 0 ? s : string.CompareOrdinal(a.Name, b.Name));
        return new DiffResult
        {
            Items = items,
            Warnings = warnings,
            Retirement = new(0, 0, absentNotRetired, 0, doc.Scope.Complete,
                doc.Scope.Complete ? null : "incomplete-snapshot")
            {
                Warnings = retirementWarnings,
            },
        };
    }

    internal static List<string> Compare(SnapshotObject doc, SnapshotObject current)
    {
        var details = new List<string>();
        if (doc.Kind != current.Kind) details.Add("kind-changed");
        if (doc.Comment != current.Comment) details.Add("comment-changed");
        var docCols = doc.Columns!.ToDictionary(c => c.Name!, StringComparer.Ordinal);
        var curCols = current.Columns!.ToDictionary(c => c.Name!, StringComparer.Ordinal);
        foreach (var c in doc.Columns!)
            if (!curCols.TryGetValue(c.Name!, out var cur)) details.Add($"column-added:{c.Name}");
            else if (SnapshotJson.ToCanonical(c) != SnapshotJson.ToCanonical(cur)) details.Add($"column-changed:{c.Name}");
        foreach (var c in current.Columns!) if (!docCols.ContainsKey(c.Name!)) details.Add($"column-removed:{c.Name}");
        if (SnapshotJson.ToCanonical(doc.PrimaryKey) != SnapshotJson.ToCanonical(current.PrimaryKey)) details.Add("primary-key-changed");
        CompareNamed(doc.UniqueConstraints!, current.UniqueConstraints!, k => k.Name, "unique-changed", details);
        CompareNamed(doc.ForeignKeys!, current.ForeignKeys!, k => k.Name, "foreign-key-changed", details);
        CompareNamed(doc.Indexes!, current.Indexes!, k => k.Name, "index-changed", details);
        return details;
    }

    internal static List<StructuredChange> CompareChanges(SnapshotObject doc, CatalogObject current)
    {
        var changes = new List<StructuredChange>();
        var objectAnnotated = IsAnnotated(current);
        Change("kind-changed", null, current.Kind, doc.Kind, doc.Kind != current.Kind, objectAnnotated);
        Change("comment-changed", null, current.NativeComment, doc.Comment, doc.Comment != current.NativeComment, objectAnnotated);

        var incoming = doc.Columns!.ToDictionary(c => c.Name!, StringComparer.Ordinal);
        var local = current.Columns.ToDictionary(c => c.Name, StringComparer.Ordinal);
        foreach (var column in doc.Columns!)
        {
            if (!local.TryGetValue(column.Name!, out var existing))
            {
                Change("column-added", column.Name, null, TypeValue(column), true, objectAnnotated);
                continue;
            }
            var annotated = objectAnnotated || IsAnnotated(existing);
            if (existing.Status == CatalogStatus.Retired)
            {
                Change("column-reactivated", column.Name, null, TypeValue(column), true, annotated);
                continue;
            }
            var typeChanged = TypeChanged(column, existing);
            var beforeType = typeChanged && column.NativeType == existing.NativeType
                ? TypeIdentity(existing) : TypeValue(existing);
            var afterType = typeChanged && column.NativeType == existing.NativeType
                ? TypeIdentity(column) : TypeValue(column);
            Change("column-type-changed", column.Name, beforeType, afterType, typeChanged, annotated);
            Change("column-nullability-changed", column.Name, Bool(existing.IsNullable), Bool(column.IsNullable),
                column.IsNullable != existing.IsNullable, annotated);
            Change("column-default-changed", column.Name, existing.DefaultValue, column.DefaultValue,
                column.DefaultValue != existing.DefaultValue, annotated);
            Change("column-identity-changed", column.Name, Bool(existing.IsIdentity), Bool(column.IsIdentity),
                column.IsIdentity != existing.IsIdentity, annotated);
            Change("column-computed-changed", column.Name, ComputedValue(existing), ComputedValue(column),
                column.IsComputed != existing.IsComputed || column.ComputedExpression != existing.ComputedExpression, annotated);
            Change("column-comment-changed", column.Name, existing.NativeComment, column.Comment,
                column.Comment != existing.NativeComment, annotated);
            Change("column-ordinal-changed", column.Name, existing.Ordinal.ToString(), column.Ordinal.ToString(),
                column.Ordinal != existing.Ordinal, annotated);
        }
        foreach (var column in current.Columns.Where(c => c.Status == CatalogStatus.Active && !incoming.ContainsKey(c.Name)))
            Change("column-retired", column.Name, TypeValue(column), null, true, objectAnnotated || IsAnnotated(column));

        Change("primary-key-changed", null, Value(SnapshotJson.FromCanonical<SnapshotKey>(current.PrimaryKeyJson)),
            Value(doc.PrimaryKey), Canonical(doc.PrimaryKey) != current.PrimaryKeyJson, objectAnnotated);
        CompareNamed(doc.UniqueConstraints!, FromJson<SnapshotKey>(current.UniqueConstraintsJson), "unique-constraint",
            objectAnnotated);
        CompareNamed(doc.ForeignKeys!, FromJson<SnapshotForeignKey>(current.ForeignKeysJson), "foreign-key",
            objectAnnotated);
        CompareNamed(doc.Indexes!, FromJson<SnapshotIndex>(current.IndexesJson), "index", objectAnnotated);
        return changes;

        void Change(string code, string? column, string? before, string? after, bool different, bool annotated)
        {
            if (!different) return;
            var b = Truncate(before);
            var a = Truncate(after);
            changes.Add(new(code, column, b.Value, a.Value, annotated, b.Truncated || a.Truncated));
        }

        void CompareNamed<T>(List<T> next, List<T> previous, string prefix, bool annotated)
        {
            var a = next.GroupBy(x => SnapshotJson.ToCanonical(x)).ToDictionary(
                x => NameOf(x.First()) ?? "", x => SnapshotJson.ToCanonical(x.ToList()), StringComparer.Ordinal);
            var b = previous.GroupBy(x => NameOf(x) ?? "").ToDictionary(
                x => x.Key, x => SnapshotJson.ToCanonical(x.ToList()), StringComparer.Ordinal);
            foreach (var key in a.Keys.Union(b.Keys).OrderBy(k => k, StringComparer.Ordinal))
            {
                var oldPresent = b.TryGetValue(key, out var oldValue);
                var newPresent = a.TryGetValue(key, out var newValue);
                if (oldPresent && newPresent && oldValue == newValue) continue;
                var code = $"{prefix}-{(oldPresent && newPresent ? "changed" : newPresent ? "added" : "removed")}";
                Change(code, null, oldPresent ? oldValue : null, newPresent ? newValue : null, true, annotated);
            }
        }
    }

    private static List<T> FromJson<T>(string? value) => SnapshotJson.FromCanonical<List<T>>(value) ?? [];
    private static string? Canonical(object? value) => value is null ? null : SnapshotJson.ToCanonical(value);
    private static string? Value(object? value) => Canonical(value);
    private static string Bool(bool value) => value ? "true" : "false";
    private static string TypeValue(SnapshotColumn c) =>
        c.NativeType ?? SnapshotJson.ToCanonical(new { c.DataType, c.MaxLength, c.Precision, c.Scale });
    private static string TypeValue(CatalogColumn c) =>
        c.NativeType;
    private static string TypeIdentity(SnapshotColumn c) =>
        SnapshotJson.ToCanonical(new { c.NativeType, c.DataType, c.MaxLength, c.Precision, c.Scale });
    private static string TypeIdentity(CatalogColumn c) =>
        SnapshotJson.ToCanonical(new { c.NativeType, c.DataType, c.MaxLength, c.Precision, c.Scale });
    private static string ComputedValue(SnapshotColumn c) =>
        SnapshotJson.ToCanonical(new { c.IsComputed, c.ComputedExpression });
    private static string ComputedValue(CatalogColumn c) =>
        SnapshotJson.ToCanonical(new { c.IsComputed, c.ComputedExpression });
    private static bool TypeChanged(SnapshotColumn next, CatalogColumn current) =>
        next.NativeType != current.NativeType || next.DataType != current.DataType || next.MaxLength != current.MaxLength
        || next.Precision != current.Precision || next.Scale != current.Scale;
    private static string? NameOf<T>(T value) => value switch
    {
        SnapshotKey key => key.Name,
        SnapshotForeignKey foreignKey => foreignKey.Name,
        SnapshotIndex index => index.Name,
        _ => null,
    };
    private static (string? Value, bool Truncated) Truncate(string? value)
    {
        const int max = 500;
        if (value is null || value.Length <= max) return (value, false);
        return (value[..max], true);
    }
    private static bool IsAnnotated(CatalogObject value) => new AnnotationState(value.DescriptionStatus, value.Description,
        value.Domain, value.IsIgnored).IsEmpty is false;
    private static bool IsAnnotated(CatalogColumn value) => new AnnotationState(value.DescriptionStatus, value.Description,
        IsSensitive: value.IsSensitive, EnumValues: value.EnumValues).IsEmpty is false;

    private static void CompareNamed<T>(List<T> doc, List<T> current, Func<T, string?> name, string label, List<string> details)
    {
        var a = doc.GroupBy(x => name(x) ?? "").ToDictionary(g => g.Key, g => SnapshotJson.ToCanonical(g.ToList()), StringComparer.Ordinal);
        var b = current.GroupBy(x => name(x) ?? "").ToDictionary(g => g.Key, g => SnapshotJson.ToCanonical(g.ToList()), StringComparer.Ordinal);
        foreach (var k in a.Keys.Union(b.Keys).OrderBy(k => k, StringComparer.Ordinal))
            if (!a.TryGetValue(k, out var x) || !b.TryGetValue(k, out var y) || x != y) details.Add($"{label}:{k}");
    }
}
