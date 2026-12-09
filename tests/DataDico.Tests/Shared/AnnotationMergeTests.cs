using DataDico.Shared.Contract;
using DataDico.Shared.Sync;

namespace DataDico.Tests.Shared;

public class AnnotationMergeTests
{
    [Theory]
    [InlineData("undocumented", "documented", "added")]
    [InlineData("documented", "documented", "unchanged")]
    [InlineData("documented", "cleared", "conflict")]
    public void Classifies_annotation_state(string local, string incoming, string expected)
    {
        var localDescription = local == "documented" ? "Locale" : null;
        var annotation = new SourceAnnotation
            { DescriptionStatus = incoming, Description = incoming == "documented" ? (localDescription ?? "Import") : null };
        var action = AnnotationMerge.Compare(annotation, local, localDescription);
        Assert.Equal(expected, action.Kind);
    }

    [Fact]
    public void Enumeration_order_is_significant()
    {
        var incoming = new ColumnAnnotation
        {
            DescriptionStatus = "documented", Description = "Etat",
            EnumValues = [new() { Value = "B", Label = "b" }, new() { Value = "A", Label = "a" }],
        };
        var local = new List<EnumValueDocument>
            { new() { Value = "A", Label = "a" }, new() { Value = "B", Label = "b" } };
        var action = AnnotationMerge.Compare(incoming, "documented", "Etat", localValues: local);
        Assert.Equal("conflict", action.Kind);
        Assert.Contains("enumValues", action.Differences);
    }

    [Fact]
    public void Object_domain_and_indicator_are_not_an_empty_local_annotation()
    {
        var incoming = new ObjectAnnotation
            { DescriptionStatus = "undocumented", Description = null, Domain = "Finance", IsIgnored = false };
        Assert.Equal("conflict", AnnotationMerge.Compare(incoming, "undocumented", null, "Ventes").Kind);
        Assert.Equal("conflict", AnnotationMerge.Compare(incoming, "undocumented", null, "Finance", true).Kind);
    }

    [Fact]
    public void Column_indicator_and_enumeration_are_not_an_empty_local_annotation()
    {
        var incoming = new ColumnAnnotation
        {
            DescriptionStatus = "undocumented", Description = null, IsSensitive = false,
            EnumValues = [new() { Value = "I", Label = "Import" }],
        };
        Assert.Equal("conflict", AnnotationMerge.Compare(incoming, "undocumented", null, localFlag: true).Kind);
        Assert.Equal("conflict", AnnotationMerge.Compare(incoming, "undocumented", null,
            localValues: [new() { Value = "A", Label = "Actif" }]).Kind);
    }
}
