using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;

namespace DataDico.Shared.Sync;

public static class RetirementActions
{
    public const string Keep = "keep";
    public const string Retire = "retire";
    public const string Reactivate = "reactivate";
}

public sealed record RetirementDecision(string Action, string? Reason = null)
{
    public bool ShouldCountAsAbsent => Action == RetirementActions.Keep && Reason is "incomplete-snapshot"
        or "enriched-dictionary";
}

public static class RetirementPolicy
{
    public static RetirementDecision Decide(SnapshotDocument document, CatalogObject current, bool present,
        bool isRenameSource = false, Guid? targetSourceId = null)
    {
        if (targetSourceId is { } sourceId && current.SourceId != sourceId)
            return new(RetirementActions.Keep, "other-source");
        if (present)
        {
            if (document.Kind == SnapshotDocument.EnrichedDictionaryKind)
                return new(RetirementActions.Keep, "enriched-dictionary");
            return new(current.Status == CatalogStatus.Retired ? RetirementActions.Reactivate : RetirementActions.Keep);
        }
        if (isRenameSource) return new(RetirementActions.Keep, "rename-source");
        if (current.Status == CatalogStatus.Retired) return new(RetirementActions.Keep, "already-retired");
        if (document.Kind == SnapshotDocument.EnrichedDictionaryKind)
            return new(RetirementActions.Keep, "enriched-dictionary");
        if (document.Scope?.Complete != true)
            return new(RetirementActions.Keep, "incomplete-snapshot");
        if (document.Scope.Schemas?.Contains(current.Schema, StringComparer.Ordinal) != true)
            return new(RetirementActions.Keep, "outside-scope");
        return current.Status == CatalogStatus.Active
            ? new(RetirementActions.Retire)
            : new(RetirementActions.Keep, "already-retired");
    }
}
