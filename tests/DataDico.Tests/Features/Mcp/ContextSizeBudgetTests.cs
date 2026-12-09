using DataDico.Features.Mcp.GetTablesContext;
using DataDico.Shared.Mcp;

namespace DataDico.Tests.Features.Mcp;

public class ContextSizeBudgetTests
{
    [Fact]
    public void Object_too_large_is_omitted_and_next_smaller_object_is_included()
    {
        var limits = Limits(16_384);
        var budget = new ContextSizeBudget();
        var oversized = Object("s.huge", new string('x', 40_000));
        var small = Object("s.small", "small");

        var result = budget.Fit("source", "Source", 2, [oversized, small], [], limits);

        Assert.Equal(["s.small"], result.Objects.Select(item => item.QualifiedName));
        var omitted = Assert.Single(result.NotReturned);
        Assert.Equal("s.huge", omitted.QualifiedName);
        Assert.Equal("object-too-large", omitted.Reason);
        Assert.True(omitted.EstimatedBytes > limits.ContextMaxResponseBytes);
    }

    [Fact]
    public void Final_envelope_is_remeasured_after_not_returned_is_added()
    {
        var limits = Limits(16_384);
        var budget = new ContextSizeBudget();
        var objects = Enumerable.Range(0, 6)
            .Select(index => Object($"s.item_{index}", new string((char)('a' + index), 3_000)))
            .ToList();

        var result = budget.Fit("source", "Source", objects.Count, objects, [], limits);
        var assembled = new GetTablesContextResult(
            "source",
            "Source",
            objects.Count,
            result.Objects,
            [],
            result.NotReturned,
            true,
            ContextSizeBudget.ContextLimits(limits));

        Assert.True(result.NotReturned.Count > 0);
        Assert.True(ContextSizeBudget.Measure(assembled) <= limits.ContextMaxResponseBytes);
    }

    [Fact]
    public void Minimum_budget_always_bounds_a_maximum_diagnostics_envelope()
    {
        var limits = Limits(16_384);
        var names = Enumerable.Range(0, limits.ContextMaxObjects)
            .Select(index => QualifiedName.Format(
                new string('"', QualifiedName.MaxPartLength - 1) + (char)('a' + index),
                new string('"', QualifiedName.MaxPartLength)))
            .ToList();
        Assert.All(names, name => Assert.Equal(QualifiedName.MaxLength - 1, name.Length));
        var unavailable = names
            .Select(name => new UnavailableTableContext(
                name,
                "not-found",
                "Objet inconnu dans cette source.",
                name))
            .ToList();

        var result = new ContextSizeBudget().Fit(
            "source",
            "Source",
            unavailable.Count,
            [],
            unavailable,
            limits,
            names);
        var assembled = new GetTablesContextResult(
            "source",
            "Source",
            unavailable.Count,
            [],
            result.Unavailable,
            result.NotReturned,
            result.Truncated,
            ContextSizeBudget.ContextLimits(limits));

        Assert.Equal(unavailable.Count, result.Unavailable.Count);
        Assert.True(ContextSizeBudget.Measure(assembled) <= limits.ContextMaxResponseBytes);
        Assert.All(result.Unavailable.Select((item, index) => (item, index)), diagnostic =>
        {
            if (diagnostic.item.IdentifierEncoding is null)
            {
                Assert.Equal(names[diagnostic.index], diagnostic.item.Requested);
                Assert.Null(diagnostic.item.RequestIndex);
            }
            else
            {
                Assert.Equal("request-index", diagnostic.item.IdentifierEncoding);
                Assert.Equal(diagnostic.index, diagnostic.item.RequestIndex);
                Assert.Equal($"@{diagnostic.index}", diagnostic.item.Requested);
            }
            Assert.Equal("not-found", diagnostic.item.Reason);
        });
        Assert.True(result.Truncated);
    }

    [Fact]
    public void Maximum_unavailable_identifier_is_preserved_when_the_envelope_has_room()
    {
        var limits = Limits(16_384);
        var name = QualifiedName.Format(
            new string('"', QualifiedName.MaxPartLength),
            new string('"', QualifiedName.MaxPartLength));

        var result = new ContextSizeBudget().Fit(
            "source",
            "Source",
            1,
            [],
            [new UnavailableTableContext(name, "not-found", "", null)],
            limits,
            [name]);

        var item = Assert.Single(result.Unavailable);
        Assert.Equal(name, item.Requested);
        Assert.Null(item.IdentifierEncoding);
        Assert.Null(item.RequestIndex);
        Assert.False(result.Truncated);
    }

    [Fact]
    public void Maximum_not_returned_identifiers_are_correlated_without_partial_names()
    {
        var limits = Limits(16_384);
        var names = Enumerable.Range(0, limits.ContextMaxObjects)
            .Select(index => QualifiedName.Format(
                new string('"', QualifiedName.MaxPartLength - 1) + (char)('a' + index),
                new string('"', QualifiedName.MaxPartLength)))
            .ToList();
        Assert.All(names, name => Assert.Equal(QualifiedName.MaxLength - 1, name.Length));
        var candidates = names
            .Select(name => Object(name, new string('x', 20_000)))
            .ToList();

        var result = new ContextSizeBudget().Fit(
            "source",
            "Source",
            names.Count,
            candidates,
            [],
            limits,
            names);
        var assembled = new GetTablesContextResult(
            "source",
            "Source",
            names.Count,
            result.Objects,
            result.Unavailable,
            result.NotReturned,
            result.Truncated,
            ContextSizeBudget.ContextLimits(limits));

        Assert.Empty(result.Objects);
        Assert.Equal(names.Count, result.NotReturned.Count);
        Assert.All(result.NotReturned.Select((item, index) => (item, index)), diagnostic =>
        {
            if (diagnostic.item.IdentifierEncoding is null)
            {
                Assert.Equal(names[diagnostic.index], diagnostic.item.QualifiedName);
                Assert.Null(diagnostic.item.RequestIndex);
            }
            else
            {
                Assert.Equal("request-index", diagnostic.item.IdentifierEncoding);
                Assert.Equal(diagnostic.index, diagnostic.item.RequestIndex);
                Assert.Equal($"@{diagnostic.index}", diagnostic.item.QualifiedName);
            }
            Assert.Equal("object-too-large", diagnostic.item.Reason);
        });
        Assert.True(result.Truncated);
        Assert.True(ContextSizeBudget.Measure(assembled) <= limits.ContextMaxResponseBytes);
    }

    private static McpLimitsOptions Limits(int bytes) => new()
    {
        ContextMaxResponseBytes = bytes,
    };

    private static TableContext Object(string qualifiedName, string description)
    {
        var separator = qualifiedName.IndexOf('.');
        return new TableContext(
            qualifiedName,
            qualifiedName[..separator],
            qualifiedName[(separator + 1)..],
            "table",
            description,
            null,
            null,
            0,
            false,
            [],
            null,
            [],
            [],
            [],
            false,
            [],
            false,
            new TableContextOmittedRelations(0, 0),
            null);
    }
}
