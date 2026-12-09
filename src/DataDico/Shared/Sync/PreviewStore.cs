using DataDico.Shared.Contract;

namespace DataDico.Shared.Sync;

public sealed class ImportPreview
{
    public ImportPreview(Guid id, SnapshotDocument document, string match, Guid? sourceId, long revision,
        DiffResult diff, string fingerprint, IReadOnlyDictionary<string, string> fingerprintEntries, DateTimeOffset createdAt)
    {
        Id = id;
        Document = document;
        Match = match;
        SourceId = sourceId;
        Revision = revision;
        Diff = diff;
        Fingerprint = fingerprint;
        FingerprintEntries = fingerprintEntries;
        CreatedAt = createdAt;
        foreach (var conflict in diff.AnnotationConflicts.Concat(diff.RelationConflicts))
            Resolutions[conflict.Id] = ResolutionChoices.KeepLocal;
    }

    public Guid Id { get; }
    public SnapshotDocument Document { get; }
    public string Match { get; }
    public Guid? SourceId { get; }
    public long Revision { get; }
    public DiffResult Diff { get; set; }
    public string Fingerprint { get; set; }
    public IReadOnlyDictionary<string, string> FingerprintEntries { get; set; }
    public DateTimeOffset CreatedAt { get; }
    public int PreviewVersion { get; set; } = 1;
    public Dictionary<string, string> Resolutions { get; } = new(StringComparer.Ordinal);
    public List<RenameAssociation> Renames { get; } = [];
    public object SyncRoot { get; } = new();
}

public enum PreviewTake { Taken, NotFound, AlreadyApplied }

public sealed class PreviewStore(TimeProvider time)
{
    public const int MaxPreviews = 20;
    public static readonly TimeSpan Ttl = TimeSpan.FromMinutes(30);

    private readonly object _gate = new();
    private readonly Dictionary<Guid, ImportPreview> _previews = new();
    private readonly Dictionary<Guid, DateTimeOffset> _applied = new();

    public void Add(ImportPreview preview)
    {
        lock (_gate)
        {
            Purge();
            while (_previews.Count >= MaxPreviews)
                _previews.Remove(_previews.Values.MinBy(p => p.CreatedAt)!.Id);
            _previews[preview.Id] = preview;
        }
    }

    public bool TryGet(Guid id, out ImportPreview? preview)
    {
        lock (_gate)
        {
            Purge();
            return _previews.TryGetValue(id, out preview);
        }
    }

    public bool TryUpdate(Guid id, ImportPreview expected, Action<ImportPreview> update)
    {
        lock (_gate)
        {
            Purge();
            if (!_previews.TryGetValue(id, out var current) || !ReferenceEquals(current, expected)) return false;
            lock (current.SyncRoot)
            {
                update(current);
                return true;
            }
        }
    }

    public PreviewTake TryTake(Guid id, long? requestedVersion, out ImportPreview? preview, out bool versionChanged)
    {
        lock (_gate)
        {
            Purge();
            versionChanged = false;
            if (!_previews.TryGetValue(id, out preview))
                return _applied.ContainsKey(id) ? PreviewTake.AlreadyApplied : PreviewTake.NotFound;
            lock (preview.SyncRoot)
            {
                if (requestedVersion is not null && requestedVersion != preview.PreviewVersion)
                {
                    versionChanged = true;
                    return PreviewTake.Taken;
                }
                _previews.Remove(id);
                return PreviewTake.Taken;
            }
        }
    }

    public void MarkApplied(Guid id)
    {
        lock (_gate) _applied[id] = time.GetUtcNow();
    }

    public void Remove(Guid id)
    {
        lock (_gate) _previews.Remove(id);
    }

    private void Purge()
    {
        var limit = time.GetUtcNow() - Ttl;
        foreach (var p in _previews.Values.Where(p => p.CreatedAt < limit).ToList()) _previews.Remove(p.Id);
        foreach (var (k, at) in _applied.Where(a => a.Value < limit).ToList()) _applied.Remove(k);
    }
}
