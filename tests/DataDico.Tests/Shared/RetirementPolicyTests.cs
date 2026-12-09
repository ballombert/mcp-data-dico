using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;
using DataDico.Shared.Sync;
using DataDico.Tests.Infrastructure;

namespace DataDico.Tests.Shared;

public class RetirementPolicyTests
{
    private static readonly Guid TargetSource = Guid.NewGuid();

    [Fact]
    public void Complete_snapshot_retires_an_absent_active_object()
    {
        var doc = TestData.Snapshot("key", "sales");
        var result = RetirementPolicy.Decide(doc, new CatalogObject { Schema = "sales", Status = CatalogStatus.Active }, false);
        Assert.Equal(RetirementActions.Retire, result.Action);
    }

    [Fact]
    public void Retired_object_is_reactivated_when_present()
    {
        var doc = TestData.Snapshot("key", "sales");
        var result = RetirementPolicy.Decide(doc, new CatalogObject { Schema = "sales", Status = CatalogStatus.Retired }, true);
        Assert.Equal(RetirementActions.Reactivate, result.Action);
    }

    [Fact]
    public void Rename_source_is_not_retired_as_an_absent_object()
    {
        var doc = TestData.Snapshot("key", "sales");
        var result = RetirementPolicy.Decide(doc, new CatalogObject { Schema = "sales", Status = CatalogStatus.Active }, false, true);
        Assert.Equal(RetirementActions.Keep, result.Action);
        Assert.Equal("rename-source", result.Reason);
    }

    [Fact]
    public void Incomplete_snapshot_keeps_absent_object_and_counts_it()
    {
        var doc = TestData.Snapshot("key", "sales");
        doc.Scope!.Complete = false;
        var result = RetirementPolicy.Decide(doc, Active(), false);
        Assert.Equal(RetirementActions.Keep, result.Action);
        Assert.Equal("incomplete-snapshot", result.Reason);
        Assert.True(result.ShouldCountAsAbsent);
    }

    [Fact]
    public void Enriched_dictionary_never_retires_or_reactivates()
    {
        var doc = TestData.Snapshot("key", "sales");
        doc.Kind = SnapshotDocument.EnrichedDictionaryKind;
        var absent = RetirementPolicy.Decide(doc, Active(), false);
        var retired = Active();
        retired.Status = CatalogStatus.Retired;
        var present = RetirementPolicy.Decide(doc, retired, true);
        Assert.All([absent, present], result =>
        {
            Assert.Equal(RetirementActions.Keep, result.Action);
            Assert.Equal("enriched-dictionary", result.Reason);
            Assert.True(result.ShouldCountAsAbsent);
        });
    }

    [Fact]
    public void Other_source_is_untouched()
    {
        var doc = TestData.Snapshot("key", "sales");
        var other = Active();
        other.SourceId = Guid.NewGuid();
        var result = RetirementPolicy.Decide(doc, other, false,
            targetSourceId: TargetSource);
        Assert.Equal(RetirementActions.Keep, result.Action);
        Assert.Equal("other-source", result.Reason);
        Assert.False(result.ShouldCountAsAbsent);
    }

    [Fact]
    public void Object_outside_schema_scope_is_untouched_and_not_counted()
    {
        var doc = TestData.Snapshot("key", "sales");
        var outside = Active();
        outside.Schema = "crm";
        var result = RetirementPolicy.Decide(doc, outside, false);
        Assert.Equal(RetirementActions.Keep, result.Action);
        Assert.Equal("outside-scope", result.Reason);
        Assert.False(result.ShouldCountAsAbsent);
    }

    [Fact]
    public void Already_retired_absent_object_is_untouched()
    {
        var doc = TestData.Snapshot("key", "sales");
        var retired = Active();
        retired.Status = CatalogStatus.Retired;
        var result = RetirementPolicy.Decide(doc, retired, false);
        Assert.Equal(RetirementActions.Keep, result.Action);
        Assert.Equal("already-retired", result.Reason);
    }

    [Fact]
    public void Empty_schema_in_complete_snapshot_warns()
    {
        var doc = TestData.Document("key", ["sales", "crm"], [], true);
        var diff = ImportDiff.Compute(doc, [Active()]);
        Assert.Equal(["schema-emptied:crm", "schema-emptied:sales"], diff.Retirement.Warnings);
    }

    [Fact]
    public void Empty_schema_in_incomplete_snapshot_does_not_warn()
    {
        var doc = TestData.Document("key", ["sales"], [], false);
        var diff = ImportDiff.Compute(doc, [Active()]);
        Assert.DoesNotContain(diff.Retirement.Warnings, warning => warning.StartsWith("schema-emptied:"));
    }

    private static CatalogObject Active() => new()
    {
        SourceId = TargetSource, Schema = "sales", Name = "orders", Status = CatalogStatus.Active,
    };
}
