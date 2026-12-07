namespace DataDico.Shared.Operations;

public static class OperationStates
{
    public const string Pending = "pending";
    public const string Running = "running";
    public const string Succeeded = "succeeded";
    public const string Failed = "failed";
    public const string Cancelled = "cancelled";
    public static bool IsFinal(string state) => state is Succeeded or Failed or Cancelled;
}

public static class OperationSteps
{
    public const string Connecting = "connecting";
    public const string CheckingScope = "checking-scope";
    public const string ReadingObjects = "reading-objects";
    public const string ReadingColumns = "reading-columns";
    public const string ReadingConstraints = "reading-constraints";
    public const string ReadingIndexes = "reading-indexes";
    public const string WritingSnapshot = "writing-snapshot";
}

public sealed record OperationError(string Code, string Message, string? Step, int? ProviderErrorCode);

public sealed record OperationCounters(int Objects, int Columns);

public sealed record OperationSnapshot(
    Guid Id,
    string Kind,
    Guid SourceId,
    string SourceName,
    string State,
    string? Step,
    OperationCounters Counters,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    OperationError? Error,
    string CorrelationId,
    bool SnapshotAvailable,
    bool? SnapshotComplete,
    IReadOnlyList<string> Warnings);
