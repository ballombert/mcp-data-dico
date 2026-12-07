namespace DataDico.Shared.Contract;

public sealed class SnapshotLimits
{
    public long MaxImportBytes { get; set; } = 50L * 1024 * 1024;
    public int MaxObjects { get; set; } = 50_000;
    public int MaxColumnsPerObject { get; set; } = 5_000;
    public int MaxSchemasPerExtraction { get; set; } = 200;
}
