using DataDico.Shared.Catalog;
using DataDico.Shared.Sync;
using DataDico.Tests.Infrastructure;

namespace DataDico.Tests.Shared;

public class RenamePlannerTests
{
    [Fact]
    public void No_mapping_without_explicit_item()
    {
        var current = TestData.Customer("sales");
        var source = new CatalogObject
        {
            Id = 42, Schema = current.Schema!, Name = current.Name!, Kind = current.Kind!,
        };
        var next = TestData.Document("k", ["sales"], [TestData.Customer("sales")]);
        next.Objects![0].Name = "customer_v2";
        var baseDiff = ImportDiff.Compute(next, [source]);

        var projected = RenamePlanner.Project(next, [source], baseDiff, []);

        Assert.DoesNotContain(projected.Items, i => i.Change == ChangeKinds.Renamed);
        Assert.Equal(ChangeKinds.Retired, Assert.Single(projected.Items, i => i.Schema == "sales" && i.Name == "customer").Change);
        Assert.Equal(ChangeKinds.Added, Assert.Single(projected.Items, i => i.Name == "customer_v2").Change);
        Assert.Single(projected.RenameCandidates.From);
        Assert.Single(projected.RenameCandidates.To);
    }
}
