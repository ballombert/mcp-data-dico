using DataDico.Shared.Catalog.Annotations;

namespace DataDico.Features.Catalog.Annotate;

public class SourceAnnotationRequest
{
    public string? DescriptionStatus { get; set; }
    public string? Description { get; set; }
}

public sealed class ObjectAnnotationRequest : SourceAnnotationRequest
{
    public string? Domain { get; set; }
    public bool? IsIgnored { get; set; }
}

public sealed class ColumnAnnotationRequest : SourceAnnotationRequest
{
    public bool? IsSensitive { get; set; }
    public List<EnumValue>? EnumValues { get; set; }
}
