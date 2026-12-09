namespace DataDico.Features.Sync.RenameMapping;

public sealed class RenameRequest
{
    public List<RenameRequestItem?>? Items { get; init; }
}

public sealed class RenameRequestItem
{
    public long? FromObjectId { get; init; }
    public RenameTarget? To { get; init; }
}

public sealed class RenameTarget
{
    public string? Schema { get; init; }
    public string? Name { get; init; }
}
