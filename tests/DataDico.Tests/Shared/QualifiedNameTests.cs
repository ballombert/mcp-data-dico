using DataDico.Shared.Mcp;

namespace DataDico.Tests.Shared;

public class QualifiedNameTests
{
    [Fact]
    public void Formats_unquoted_parts()
    {
        Assert.Equal("a.b", QualifiedName.Format("a", "b"));
    }

    [Theory]
    [InlineData("ma.base", "t\"x", "\"ma.base\".\"t\"\"x\"")]
    [InlineData(" leading", "trailing ", "\" leading\".\"trailing \"")]
    public void Quotes_parts_that_require_it(string schema, string name, string expected)
    {
        Assert.Equal(expected, QualifiedName.Format(schema, name));
    }

    [Theory]
    [InlineData("a.b", "a", "b")]
    [InlineData("\"ma.base\".\"t\"\"x\"", "ma.base", "t\"x")]
    public void Format_and_parse_round_trip(string formatted, string schema, string name)
    {
        Assert.True(QualifiedName.TryParse(formatted, out var actualSchema, out var actualName));
        Assert.Equal(schema, actualSchema);
        Assert.Equal(name, actualName);
        Assert.Equal(formatted, QualifiedName.Format(actualSchema, actualName));
    }

    [Fact]
    public void Preserves_case()
    {
        Assert.True(QualifiedName.TryParse("Mixed.Case", out var schema, out var name));
        Assert.Equal("Mixed", schema);
        Assert.Equal("Case", name);
        Assert.Equal("Mixed.Case", QualifiedName.Format(schema, name));
    }

    [Fact]
    public void Formats_maximum_parts_including_quotes()
    {
        var part = new string('"', QualifiedName.MaxPartLength);

        var formatted = QualifiedName.Format(part, part);

        Assert.Equal(602, QualifiedName.MaxEscapedPartLength);
        Assert.Equal(1205, QualifiedName.MaxLength);
        Assert.Equal(QualifiedName.MaxLength, formatted.Length);
        Assert.True(QualifiedName.TryParse(formatted, out var schema, out var name));
        Assert.Equal(part, schema);
        Assert.Equal(part, name);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("a.b.c")]
    [InlineData("\"a.b")]
    [InlineData("a.\"b\"c")]
    [InlineData(" a.b")]
    [InlineData("a.b ")]
    [InlineData(".b")]
    [InlineData("a.")]
    public void Rejects_invalid_names(string value)
    {
        Assert.False(QualifiedName.TryParse(value, out _, out _));
    }

    [Fact]
    public void Rejects_names_longer_than_maximum()
    {
        Assert.False(QualifiedName.TryParse(
            $"{new string('a', QualifiedName.MaxLength)}.b",
            out _,
            out _));
    }

    [Fact]
    public void Rejects_parts_longer_than_maximum()
    {
        Assert.Throws<ArgumentException>(() =>
            QualifiedName.Format(new string('s', QualifiedName.MaxPartLength + 1), "name"));
        Assert.False(QualifiedName.TryParse(
            $"{new string('s', QualifiedName.MaxPartLength + 1)}.name",
            out _,
            out _));
    }
}
