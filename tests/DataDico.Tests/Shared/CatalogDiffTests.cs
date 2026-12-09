using DataDico.Shared.Catalog;
using DataDico.Shared.Catalog.Annotations;
using DataDico.Shared.Contract;
using DataDico.Shared.Sync;
using DataDico.Tests.Infrastructure;

namespace DataDico.Tests.Shared;

public class CatalogDiffTests
{
    public static TheoryData<string> StructuredCodes => new()
    {
        "kind-changed", "comment-changed", "primary-key-changed",
        "unique-constraint-added", "unique-constraint-removed", "unique-constraint-changed",
        "foreign-key-added", "foreign-key-removed", "foreign-key-changed",
        "index-added", "index-removed", "index-changed",
        "column-added", "column-retired", "column-reactivated", "column-type-changed",
        "column-nullability-changed", "column-default-changed", "column-identity-changed",
        "column-computed-changed", "column-comment-changed", "column-ordinal-changed",
    };

    [Theory]
    [MemberData(nameof(StructuredCodes))]
    public void Structured_changes(string expectedCode)
    {
        var next = TestData.Table("sales", "orders",
            TestData.Col("id", 2, "decimal(12,2)", true, "Nouveau"),
            TestData.Col("new_column", 3),
            TestData.Col("reactivated", 4));
        next.Kind = "view";
        next.Comment = "Nouveau commentaire";
        next.Columns![0].Precision = 12;
        next.Columns[0].Scale = 2;
        next.Columns[0].DefaultValue = "2";
        next.Columns[0].IsIdentity = true;
        next.Columns[0].IsComputed = true;
        next.Columns[0].ComputedExpression = "x";
        next.PrimaryKey = new SnapshotKey { Name = "new_pk", Columns = ["id"] };
        next.UniqueConstraints =
            [Key("changed", "new_column"), Key("added", "id")];
        next.ForeignKeys =
            [ForeignKey("changed", "new_column"), ForeignKey("added", "id")];
        next.Indexes =
            [Index("changed", "new_column"), Index("added", "id")];

        var previous = TestData.Table("sales", "orders",
            TestData.Col("id", 1, "decimal(10,2)", false, "Ancien"),
            TestData.Col("retired", 5),
            TestData.Col("reactivated", 4));
        previous.Comment = "Ancien commentaire";
        previous.UniqueConstraints = [Key("removed", "retired"), Key("changed", "retired")];
        previous.ForeignKeys = [ForeignKey("removed", "retired"), ForeignKey("changed", "retired")];
        previous.Indexes = [Index("removed", "retired"), Index("changed", "retired")];

        var current = new CatalogObject
        {
            Schema = previous.Schema!, Name = previous.Name!, Kind = "table", NativeComment = previous.Comment,
            DescriptionStatus = DescriptionStatus.Documented, Description = "Annotation objet",
        };
        CatalogMapping.CopyTechnical(previous, current);
        foreach (var source in previous.Columns!)
        {
            var column = new CatalogColumn
            {
                DescriptionStatus = source.Name == "id" ? DescriptionStatus.Documented : DescriptionStatus.Undocumented,
                Description = source.Name == "id" ? "Annotation colonne" : null,
            };
            CatalogMapping.CopyColumn(source, column);
            if (source.Name == "reactivated") column.Status = CatalogStatus.Retired;
            current.Columns.Add(column);
        }

        var changes = ImportDiff.CompareChanges(next, current);
        var change = Assert.Single(changes, c => c.Code == expectedCode);
        Assert.True(change.Annotated);
    }

    private static SnapshotKey Key(string name, string column) => new() { Name = name, Columns = [column] };
    private static SnapshotForeignKey ForeignKey(string name, string column) => new()
    {
        Name = name, Columns = [column], ReferencedSchema = "sales", ReferencedObject = "customer",
        ReferencedColumns = ["id"],
    };
    private static SnapshotIndex Index(string name, string column) => new()
    {
        Name = name, Columns = [new SnapshotIndexColumn { Name = column }],
    };
}
