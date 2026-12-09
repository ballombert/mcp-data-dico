using DataDico.Features.Catalog.Annotate;
using DataDico.Shared.Catalog.Annotations;

namespace DataDico.Tests.Catalog;

public class AnnotationValidatorTests
{
    [Theory]
    [InlineData(4000, false)]
    [InlineData(4001, true)]
    public void Description_boundaries(int length, bool invalid)
    {
        var request = new ObjectAnnotationRequest
        {
            DescriptionStatus = "documented", Description = new string('a', length), IsIgnored = false,
        };
        Assert.Equal(invalid, AnnotationValidator.Validate(request).Any(x => x.Path == "description"));
    }

    [Theory]
    [InlineData(100, false)]
    [InlineData(101, true)]
    public void Domain_boundaries(int length, bool invalid)
    {
        var request = new ObjectAnnotationRequest
        {
            DescriptionStatus = "undocumented", Domain = new string('a', length), IsIgnored = false,
        };
        Assert.Equal(invalid, AnnotationValidator.Validate(request).Any(x => x.Path == "domain"));
    }

    [Fact]
    public void Cleared_description_rejects_non_null_and_spaces_only_documented()
    {
        var cleared = new SourceAnnotationRequest { DescriptionStatus = "cleared", Description = "x" };
        Assert.Contains(AnnotationValidator.Validate(cleared), x => x.Code == "description-not-allowed");
        var documented = new SourceAnnotationRequest { DescriptionStatus = "documented", Description = "   " };
        Assert.Contains(AnnotationValidator.Validate(documented), x => x.Code == "description-required");
    }

    [Theory]
    [InlineData(500, false)]
    [InlineData(501, true)]
    public void Enum_values_count(int count, bool invalid)
    {
        var values = Enumerable.Range(0, count).Select(i => new EnumValue(i.ToString(), "label")).ToList();
        var request = new ColumnAnnotationRequest
        {
            DescriptionStatus = "undocumented", IsSensitive = false, EnumValues = values,
        };
        Assert.Equal(invalid, AnnotationValidator.Validate(request).Any(x => x.Code == "too-many-enum-values"));
    }

    [Theory]
    [InlineData(200, false)]
    [InlineData(201, true)]
    public void Enum_value_boundaries(int length, bool invalid)
    {
        var request = Column([new EnumValue(new string('a', length), "label")]);
        Assert.Equal(invalid, AnnotationValidator.Validate(request).Any(x => x.Code == "enum-value-too-long"));
    }

    [Fact]
    public void Enum_values_are_ordinal_and_report_indexed_duplicate()
    {
        Assert.Empty(AnnotationValidator.Validate(Column([new("a", "one"), new("A", "two")])));
        var duplicate = AnnotationValidator.Validate(Column([new("a", "one"), new("a", "two")]));
        Assert.Contains(duplicate, x => x.Path == "enumValues[1].value" && x.Code == "duplicate-enum-value");
        Assert.Contains(AnnotationValidator.Validate(Column([new("x", " ")])), x => x.Code == "enum-label-required");
    }

    private static ColumnAnnotationRequest Column(List<EnumValue> values) => new()
    {
        DescriptionStatus = "undocumented", IsSensitive = false, EnumValues = values,
    };
}
