namespace DataDico.Shared.Contract;

public sealed class SnapshotStore(string directory)
{
    public static readonly TimeSpan Retention = TimeSpan.FromDays(7);

    public string PathFor(Guid operationId) => System.IO.Path.Combine(directory, $"{operationId:N}.json");

    public async Task SaveAsync(Guid operationId, SnapshotDocument document, CancellationToken ct)
    {
        Directory.CreateDirectory(directory);
        var final = PathFor(operationId);
        var temp = final + ".tmp";
        try
        {
            await using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                await SnapshotJson.WriteAsync(stream, document, ct);
            ct.ThrowIfCancellationRequested();
            File.Move(temp, final, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    public bool Exists(Guid operationId) => File.Exists(PathFor(operationId));

    public Stream OpenRead(Guid operationId) =>
        new FileStream(PathFor(operationId), FileMode.Open, FileAccess.Read, FileShare.Read);

    public void PurgeOlderThan(DateTime utcLimit)
    {
        if (!Directory.Exists(directory)) return;
        foreach (var file in Directory.EnumerateFiles(directory, "*.json*"))
            if (File.GetLastWriteTimeUtc(file) < utcLimit)
                File.Delete(file);
    }
}
