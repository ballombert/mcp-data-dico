using DataDico.Shared.Contract;
using DataDico.Shared.Introspection;

namespace DataDico.Tests.Extraction;

public class SnapshotAssemblerTests
{
    [Fact]
    public void Sorts_objects_columns_and_constraints_without_merging_homonyms()
    {
        ObjectRow[] objects =
        [
            new("sales", "z", "table", ""),
            new("sales", "customer", "table", null),
            new("hr", "customer", "table", "HR"),
            new("sales", "Customer", "view", null),
        ];
        ColumnRow[] columns =
        [
            new("sales", "customer", new SnapshotColumn { Name = "second", Ordinal = 2 }),
            new("hr", "customer", new SnapshotColumn { Name = "hr_id", Ordinal = 1 }),
            new("sales", "customer", new SnapshotColumn { Name = "first", Ordinal = 1 }),
            new("sales", "Customer", new SnapshotColumn { Name = "view_id", Ordinal = 1 }),
        ];
        KeyRow[] keys =
        [
            new("sales", "customer", "uq_z", false, "second", 2),
            new("sales", "customer", "pk", true, "second", 2),
            new("sales", "customer", "uq_a", false, "first", 1),
            new("sales", "customer", "pk", true, "first", 1),
            new("sales", "customer", "uq_z", false, "first", 1),
        ];
        ForeignKeyRow[] foreignKeys =
        [
            new("sales", "customer", "fk_z", "first", 1, "hr", "customer", "hr_id", "CASCADE", "NO ACTION"),
            new("sales", "customer", "fk_a", "first", 1, "hr", "customer", "hr_id", "CASCADE", "NO ACTION"),
        ];
        IndexRow[] indexes =
        [
            new("sales", "customer", "ix_z", false, false, "btree", null, "second", null, 1, false, false),
            new("sales", "customer", "ix_a", false, false, "btree", null, "first", null, 1, false, false),
        ];

        var result = SnapshotAssembler.Assemble(objects, columns, keys, foreignKeys, indexes);

        Assert.Equal([("hr", "customer"), ("sales", "Customer"), ("sales", "customer"), ("sales", "z")],
            result.Select(o => (o.Schema, o.Name)));
        Assert.Equal(["hr_id"], result[0].Columns!.Select(c => c.Name));
        Assert.Equal(["view_id"], result[1].Columns!.Select(c => c.Name));
        var customer = result[2];
        Assert.Equal(["first", "second"], customer.Columns!.Select(c => c.Name));
        Assert.Equal(["first", "second"], customer.PrimaryKey!.Columns);
        Assert.Equal(["uq_a", "uq_z"], customer.UniqueConstraints!.Select(k => k.Name));
        Assert.Equal(["first", "second"], customer.UniqueConstraints![1].Columns);
        Assert.Equal(["fk_a", "fk_z"], customer.ForeignKeys!.Select(f => f.Name));
        Assert.Equal(["ix_a", "ix_z"], customer.Indexes!.Select(i => i.Name));
        Assert.Null(result[3].Comment);
    }

    [Fact]
    public void Orders_composite_foreign_key_pairs_by_constraint_position()
    {
        ForeignKeyRow[] foreignKeys =
        [
            new("sales", "child", "fk", "child_first", 2, "other", "parent", "parent_first", "CASCADE", "RESTRICT"),
            new("sales", "child", "fk", "child_second", 1, "other", "parent", "parent_second", "CASCADE", "RESTRICT"),
        ];

        var result = SnapshotAssembler.Assemble([new("sales", "child", "table", null)], [], [], foreignKeys, []);

        var fk = Assert.Single(Assert.Single(result).ForeignKeys!);
        Assert.Equal("fk", fk.Name);
        Assert.Equal(("other", "parent", "CASCADE", "RESTRICT"),
            (fk.ReferencedSchema, fk.ReferencedObject, fk.OnDelete, fk.OnUpdate));
        Assert.Equal(["child_second", "child_first"], fk.Columns);
        Assert.Equal(["parent_second", "parent_first"], fk.ReferencedColumns);
    }

    [Fact]
    public void Orders_index_keys_before_included_columns_and_preserves_flags_and_expressions()
    {
        IndexRow[] indexes =
        [
            new("sales", "orders", "ix", true, false, "nonclustered", "[status] IS NOT NULL", "included_second", null, 4, false, true),
            new("sales", "orders", "ix", true, false, "nonclustered", "[status] IS NOT NULL", "key_second", null, 2, true, false),
            new("sales", "orders", "ix", true, false, "nonclustered", "[status] IS NOT NULL", "included_first", null, 3, false, true),
            new("sales", "orders", "ix", true, false, "nonclustered", "[status] IS NOT NULL", null, "lower(name)", 1, false, false),
        ];

        var result = SnapshotAssembler.Assemble([new("sales", "orders", "table", null)], [], [], [], indexes);

        var index = Assert.Single(Assert.Single(result).Indexes!);
        Assert.True(index.IsUnique);
        Assert.False(index.IsPrimaryKey);
        Assert.Equal("nonclustered", index.Type);
        Assert.Equal("[status] IS NOT NULL", index.Filter);
        Assert.Equal(4, index.Columns!.Count);
        Assert.Null(index.Columns[0].Name);
        Assert.Equal("lower(name)", index.Columns[0].Expression);
        Assert.Equal("key_second", index.Columns[1].Name);
        Assert.True(index.Columns[1].IsDescending);
        Assert.Equal(["included_first", "included_second"], index.Columns.Skip(2).Select(c => c.Name));
        Assert.Equal([false, false, true, true], index.Columns.Select(c => c.IsIncluded));
    }
}
