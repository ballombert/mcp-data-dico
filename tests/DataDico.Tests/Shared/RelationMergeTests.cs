using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;
using DataDico.Shared.Sync;

namespace DataDico.Tests.Shared;

public class RelationMergeTests
{
    [Fact]
    public void Same_key_compares_annotation_and_pairs()
    {
        var from = new CatalogObject { Id = 1, Schema = "s", Name = "orders" };
        var to = new CatalogObject { Id = 2, Schema = "s", Name = "customer" };
        var a = new CatalogColumn { Id = 10, Name = "customer_id" };
        var b = new CatalogColumn { Id = 20, Name = "id" };
        from.Columns.Add(a);
        to.Columns.Add(b);
        var relation = new BusinessRelationEntity
        {
            Key = "key", FromObjectId = 1, ToObjectId = 2, Description = "jointure",
            ColumnPairs = [new() { Ordinal = 1, FromColumnId = 10, ToColumnId = 20 }],
        };
        var incoming = Incoming("key", "autre");
        var differences = RelationMerge.Differences(incoming, relation,
            new Dictionary<long, CatalogObject> { [1] = from, [2] = to },
            new Dictionary<long, CatalogColumn> { [10] = a, [20] = b });
        Assert.Equal(["description"], differences);
    }

    [Fact]
    public void Signature_matches_relation_independently_of_key()
    {
        var incoming = Incoming("new-key", "jointure");
        Assert.Equal(RelationMerge.Signature(incoming),
            RelationMerge.Signature(Incoming("other-key", "jointure")));
    }

    private static DictionaryRelation Incoming(string key, string description) => new()
    {
        Key = key, Description = description,
        From = new() { Schema = "s", Name = "orders" }, To = new() { Schema = "s", Name = "customer" },
        ColumnPairs = [new() { From = "customer_id", To = "id" }],
    };
}
