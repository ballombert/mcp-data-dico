namespace DataDico.Features.Import.ResolveConflicts;

public sealed class ResolutionRequest
{
    public long? PreviewVersion { get; set; }
    public string? All { get; set; }
    public List<ResolutionItem>? Items { get; set; }
}

public sealed class ResolutionItem
{
    public string? Id { get; set; }
    public string? Choice { get; set; }
}
