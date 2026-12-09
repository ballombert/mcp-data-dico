using DataDico.Shared.Catalog;
using DataDico.Shared.Catalog.Annotations;
using DataDico.Shared.Contract;

namespace DataDico.Shared.Sync;

public static class AnnotationMerge
{
    public static AnnotationAction Compare(SourceAnnotation? incoming, string localStatus, string? localDescription,
        string? localDomain = null, bool localFlag = false, IReadOnlyList<EnumValueDocument>? localValues = null)
    {
        if (incoming is null || IsEmpty(incoming)) return new("unchanged", false, []);
        var local = new AnnotationState(localStatus, localDescription, localDomain,
            localFlag && incoming is ObjectAnnotation, localFlag && incoming is ColumnAnnotation,
            localValues?.Select(v => new EnumValue(v.Value!, v.Label!)).ToList());
        if (local.IsEmpty) return new("added", true, []);

        var differences = new List<string>();
        if (incoming.DescriptionStatus != localStatus) differences.Add("descriptionStatus");
        if (incoming.Description != localDescription) differences.Add("description");
        if (incoming is ObjectAnnotation o)
        {
            if (o.Domain != localDomain) differences.Add("domain");
            if (o.IsIgnored != localFlag) differences.Add("isIgnored");
        }
        if (incoming is ColumnAnnotation c)
        {
            if (c.IsSensitive != localFlag) differences.Add("isSensitive");
            var values = localValues ?? [];
            if (c.EnumValues.Count != values.Count ||
                !c.EnumValues.Select(x => (x.Value, x.Label)).SequenceEqual(values.Select(x => (x.Value, x.Label))))
                differences.Add("enumValues");
        }
        return differences.Count == 0 ? new("unchanged", false, []) : new("conflict", false, differences);
    }

    public static bool IsEmpty(SourceAnnotation a) =>
        a.DescriptionStatus == "undocumented" && a.Description is null &&
        a is not ObjectAnnotation { Domain: not null } &&
        a is not ObjectAnnotation { IsIgnored: true } &&
        a is not ColumnAnnotation { IsSensitive: true } &&
        a is not ColumnAnnotation { EnumValues.Count: > 0 };

    public static SourceAnnotation Local(Source source) => new()
        { DescriptionStatus = source.DescriptionStatus, Description = source.Description };

    public static ObjectAnnotation Local(CatalogObject target) => new()
        { DescriptionStatus = target.DescriptionStatus, Description = target.Description, Domain = target.Domain, IsIgnored = target.IsIgnored };

    public static ColumnAnnotation Local(CatalogColumn target) => new()
    {
        DescriptionStatus = target.DescriptionStatus, Description = target.Description, IsSensitive = target.IsSensitive,
        EnumValues = target.EnumValues.Select(v => new EnumValueDocument { Value = v.Value, Label = v.Label }).ToList(),
    };

    public static void Apply(SourceAnnotation incoming, Source target, DateTimeOffset now)
    {
        target.DescriptionStatus = incoming.DescriptionStatus;
        target.Description = incoming.Description;
        target.AnnotationVersion++;
        target.AnnotatedAt = now;
    }

    public static void Apply(ObjectAnnotation incoming, CatalogObject target, DateTimeOffset now)
    {
        target.DescriptionStatus = incoming.DescriptionStatus;
        target.Description = incoming.Description;
        target.Domain = incoming.Domain;
        target.IsIgnored = incoming.IsIgnored;
        target.AnnotationVersion++;
        target.AnnotatedAt = now;
    }

    public static void Apply(ColumnAnnotation incoming, CatalogColumn target, DateTimeOffset now)
    {
        target.DescriptionStatus = incoming.DescriptionStatus;
        target.Description = incoming.Description;
        target.IsSensitive = incoming.IsSensitive;
        target.EnumValues = incoming.EnumValues.Select(v => new DataDico.Shared.Catalog.Annotations.EnumValue(v.Value!, v.Label!)).ToList();
        target.AnnotationVersion++;
        target.AnnotatedAt = now;
    }
}

public sealed record AnnotationAction(string Kind, bool Apply, IReadOnlyList<string> Differences);
