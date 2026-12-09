namespace DataDico.Shared.Catalog.Annotations;

public sealed record AnnotationState(string DescriptionStatus = global::DataDico.Shared.Catalog.Annotations.DescriptionStatus.Undocumented,
    string? Description = null, string? Domain = null, bool IsIgnored = false, bool IsSensitive = false,
    IReadOnlyList<EnumValue>? EnumValues = null)
{
    public bool IsEmpty =>
        DescriptionStatus == global::DataDico.Shared.Catalog.Annotations.DescriptionStatus.Undocumented
        && Description is null
        && Domain is null
        && !IsIgnored
        && !IsSensitive
        && (EnumValues is null || EnumValues.Count == 0);
}
