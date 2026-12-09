namespace DataDico.Features.Catalog.Domains;

public sealed class DomainUpsertRequest
{
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string Icon { get; set; } = "mdi-folder-outline";
    public string? Color { get; set; }
    public Guid? ParentId { get; set; }
}

public sealed class DomainMoveRequest
{
    public Guid? ParentId { get; set; }
}

public sealed class DomainAssignmentRequest
{
    public List<Guid> DomainIds { get; set; } = [];
}

public sealed class BulkDomainAssignmentRequest
{
    public List<BulkObjectVersion> Objects { get; set; } = [];
    public Guid DomainId { get; set; }
}

public sealed record BulkObjectVersion(long Id, long AnnotationVersion);

public sealed class DomainMergeRequest
{
    public Guid SourceId { get; set; }
    public Guid TargetId { get; set; }
}
