using DataDico.Shared.Contract;

namespace DataDico.Shared.Sync;

public static class ResolutionChoices
{
    public const string KeepLocal = "keep-local";
    public const string Replace = "replace";
    public static bool IsValid(string? value) => value is KeepLocal or Replace;
}

public sealed record ConflictTarget(string Type, string? Schema = null, string? Object = null, string? Column = null,
    string? RelationKey = null);

public sealed record ConflictItem(string Id, ConflictTarget Target, object Local, object Incoming,
    IReadOnlyList<string> Differences, string Choice);

public sealed record ImportPlan(DiffResult Diff, string Fingerprint, IReadOnlyDictionary<string, string> FingerprintEntries);
