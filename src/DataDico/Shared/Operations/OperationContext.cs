namespace DataDico.Shared.Operations;

public interface IProgressReporter
{
    void Step(string step);
    void Count(int objects, int columns);
}

public sealed class OperationContext : IProgressReporter
{
    private readonly object _gate = new();
    private string _state = OperationStates.Pending;
    private string? _step;
    private OperationCounters _counters = new(0, 0);
    private DateTimeOffset? _endedAt;
    private OperationError? _error;
    private bool _snapshotAvailable;
    private bool? _snapshotComplete;
    private IReadOnlyList<string> _warnings = [];
    private bool _userCancelled;

    internal OperationContext(Guid id, string kind, Guid sourceId, string sourceName, TimeSpan timeout, TimeProvider time)
    {
        Id = id;
        Kind = kind;
        SourceId = sourceId;
        SourceName = sourceName;
        StartedAt = time.GetUtcNow();
        CorrelationId = Guid.NewGuid().ToString("N");
        Cancellation = new CancellationTokenSource(timeout, time);
        Time = time;
    }

    public Guid Id { get; }
    public string Kind { get; }
    public Guid SourceId { get; }
    public string SourceName { get; }
    public DateTimeOffset StartedAt { get; }
    public string CorrelationId { get; }
    public CancellationTokenSource Cancellation { get; }
    public CancellationToken Token => Cancellation.Token;
    private TimeProvider Time { get; }

    public string? CurrentStep { get { lock (_gate) return _step; } }
    public bool UserCancelled { get { lock (_gate) return _userCancelled; } }

    public void Step(string step) { lock (_gate) { _step = step; } }
    public void Count(int objects, int columns) { lock (_gate) { _counters = new(objects, columns); } }

    internal void MarkRunning() { lock (_gate) { if (_state == OperationStates.Pending) _state = OperationStates.Running; } }

    internal void Succeed(bool complete, IReadOnlyList<string> warnings) => Finish(OperationStates.Succeeded, null, () =>
    {
        _snapshotAvailable = true;
        _snapshotComplete = complete;
        _warnings = warnings;
    });

    internal void Fail(string code, string message, int? providerErrorCode) =>
        Finish(OperationStates.Failed, new OperationError(code, message, _step, providerErrorCode));

    internal void MarkCancelled() =>
        Finish(OperationStates.Cancelled, new OperationError("cancelled", "Operation annulee par l'utilisateur.", _step, null));

    internal string? RequestCancel()
    {
        lock (_gate)
        {
            if (OperationStates.IsFinal(_state)) return _state;
            _userCancelled = true;
            Cancellation.Cancel();
        }
        return null;
    }

    internal void SnapshotRemoved() { lock (_gate) { _snapshotAvailable = false; } }

    private void Finish(string state, OperationError? error, Action? apply = null)
    {
        lock (_gate)
        {
            if (OperationStates.IsFinal(_state)) return;
            _state = state;
            _error = error is null ? null : error with { Step = _step };
            _endedAt = Time.GetUtcNow();
            apply?.Invoke();
            Cancellation.Dispose();
        }
    }

    public OperationSnapshot ToSnapshot()
    {
        lock (_gate)
            return new(Id, Kind, SourceId, SourceName, _state, _step, _counters, StartedAt, _endedAt, _error,
                CorrelationId, _snapshotAvailable, _snapshotComplete, _warnings);
    }
}
