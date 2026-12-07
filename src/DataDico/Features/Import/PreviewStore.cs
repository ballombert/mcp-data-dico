using DataDico.Shared.Contract;

namespace DataDico.Features.Import;

public sealed record ImportPreview(
    Guid Id, SnapshotDocument Document, string Match, Guid? SourceId, long Revision, DiffResult Diff, DateTimeOffset CreatedAt);

public enum PreviewTake { Taken, NotFound, AlreadyApplied }

/// <summary>Apercus en memoire, consommation unique (max 20, TTL 30 min).</summary>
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

    public PreviewTake TryTake(Guid id, out ImportPreview? preview)
    {
        lock (_gate)
        {
            Purge();
            if (_previews.Remove(id, out preview)) return PreviewTake.Taken;
            return _applied.ContainsKey(id) ? PreviewTake.AlreadyApplied : PreviewTake.NotFound;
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
