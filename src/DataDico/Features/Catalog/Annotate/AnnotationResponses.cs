using DataDico.Shared.Catalog;
using DataDico.Shared.Catalog.Annotations;

namespace DataDico.Features.Catalog.Annotate;

public sealed record AnnotationTarget(string Type, object Id, string QualifiedName);

public sealed class AnnotationResponse
{
    public required AnnotationTarget Target { get; init; }
    public required object Annotation { get; init; }
    public string? NativeComment { get; init; }
    public required long AnnotationVersion { get; init; }
    public DateTimeOffset? AnnotatedAt { get; init; }

    public static AnnotationResponse From(Source source) => new()
    {
        Target = new("source", source.Id, source.DisplayName),
        Annotation = new { source.DescriptionStatus, source.Description },
        AnnotationVersion = source.AnnotationVersion,
        AnnotatedAt = source.AnnotatedAt,
    };

    public static AnnotationResponse From(CatalogObject obj) => new()
    {
        Target = new("object", obj.Id, $"{obj.Schema}.{obj.Name}"),
        Annotation = new
        {
            obj.DescriptionStatus, obj.Description, obj.Domain, obj.IsIgnored,
        },
        NativeComment = obj.NativeComment,
        AnnotationVersion = obj.AnnotationVersion,
        AnnotatedAt = obj.AnnotatedAt,
    };

    public static AnnotationResponse From(CatalogColumn column, string qualifiedName) => new()
    {
        Target = new("column", column.Id, $"{qualifiedName}.{column.Name}"),
        Annotation = new
        {
            column.DescriptionStatus, column.Description, column.IsSensitive, EnumValues = column.EnumValues,
        },
        NativeComment = column.NativeComment,
        AnnotationVersion = column.AnnotationVersion,
        AnnotatedAt = column.AnnotatedAt,
    };
}
