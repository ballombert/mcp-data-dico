using System.Text.Json;
using DataDico.Shared.Contract;
using DataDico.Tests.Infrastructure;

namespace DataDico.Tests.Contract;

public class ContractSchemaTests
{
    [Fact]
    public void Examples_are_valid()
    {
        var examples = Directory.GetFiles(Path.Combine(ContractSchema.ContractsDir, "examples"), "*.json");
        Assert.NotEmpty(examples);
        foreach (var file in examples)
        {
            var json = File.ReadAllText(file);
            ContractSchema.AssertValid(json);
            var doc = JsonSerializer.Deserialize<SnapshotDocument>(json, SnapshotJson.Options)!;
            Assert.Empty(new SnapshotValidator(new SnapshotLimits()).Validate(doc));
        }
    }

    [Fact]
    public void Serialized_document_matches_schema()
    {
        ContractSchema.AssertValid(JsonSerializer.Serialize(TestData.Snapshot("k", "a", "b"), SnapshotJson.Options));
    }

    [Fact]
    public void Schema_rejects_extra_properties_and_bad_engine()
    {
        var doc = TestData.Snapshot("k", "a");
        doc.Source!.Engine = "oracle";
        var node = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(doc, SnapshotJson.Options))!;
        node["password"] = "x";
        Assert.False(ContractSchema.Evaluate(node.ToJsonString()).IsValid);
    }

    [Fact]
    public void Enriched_examples_are_valid()
    {
        foreach (var name in new[] { "enriched-mysql.json", "enriched-sqlserver.json" })
        {
            var json = File.ReadAllText(Path.Combine(ContractSchema.ContractsDir, "examples", name));
            ContractSchema.AssertValid(json);
            var document = JsonSerializer.Deserialize<SnapshotDocument>(json, SnapshotJson.Options)!;
            Assert.Empty(new SnapshotValidator(new SnapshotLimits()).Validate(document));
        }
    }
}

public class SnapshotValidatorTests
{
    private static IReadOnlyList<ValidationIssue> Validate(SnapshotDocument doc, SnapshotLimits? limits = null) =>
        new SnapshotValidator(limits ?? new SnapshotLimits()).Validate(doc);

    [Fact]
    public void Valid_document_has_no_issue() => Assert.Empty(Validate(TestData.Snapshot("k", "a")));

    [Fact]
    public void Missing_fields_are_reported()
    {
        var issues = Validate(new SnapshotDocument());
        Assert.Contains(issues, i => i.Path == "formatVersion" && i.Code == "missing-field");
    }

    [Fact]
    public void Minor_version_is_accepted_but_major_is_not()
    {
        var doc = TestData.Snapshot("k", "a");
        doc.FormatVersion = "1.7";
        Assert.Empty(Validate(doc));
        doc.FormatVersion = "2.0";
        Assert.Contains(Validate(doc), i => i.Code == "unsupported-format-version");
    }

    [Fact]
    public void Column_errors_are_reported()
    {
        var doc = TestData.Snapshot("k", "a");
        doc.Objects![0].Columns!.Add(TestData.Col("id", 9));
        doc.Objects[1].Columns!.Clear();
        var issues = Validate(doc);
        Assert.Contains(issues, i => i.Code == "duplicate-column");
        Assert.Contains(issues, i => i.Path == "objects[1].columns" && i.Code == "missing-field");
    }

    [Fact]
    public void Foreign_key_errors_are_reported()
    {
        var doc = TestData.Snapshot("k", "a");
        var fk = doc.Objects![1].ForeignKeys![0];
        fk.ReferencedObject = "missing";
        fk.Columns = ["customer_id", "unknown"];
        var codes = Validate(doc).Select(i => i.Code).ToList();
        Assert.Contains("dangling-reference", codes);
        Assert.Contains("fk-column-count-mismatch", codes);
        Assert.Contains("unknown-column-reference", codes);
    }

    [Fact]
    public void Limits_are_enforced()
    {
        var limits = new SnapshotLimits { MaxObjects = 1, MaxColumnsPerObject = 2 };
        Assert.Contains(Validate(TestData.Snapshot("k", "a"), limits), i => i.Code == "too-many-objects");
        var doc = TestData.Document("k", ["a"], [TestData.Customer("a")]);
        Assert.Contains(Validate(doc, limits), i => i.Code == "too-many-columns");
    }

    [Fact]
    public void Maximum_identifier_names_are_accepted_consistently()
    {
        var part = new string('a', 300);
        var doc = TestData.Document(
            "k",
            [part],
            [TestData.Table(part, part, TestData.Col(part, 1))]);

        Assert.Empty(Validate(doc));
        ContractSchema.AssertValid(System.Text.Json.JsonSerializer.Serialize(doc, SnapshotJson.Options));

        doc.Objects![0].Name += "a";
        Assert.Contains(Validate(doc), issue =>
            issue.Path == "objects[0]" && issue.Code == "invalid-value");
    }

    [Fact]
    public void Foreign_key_to_schema_outside_scope_is_allowed()
    {
        var doc = TestData.Snapshot("k", "a");
        doc.Objects![1].ForeignKeys![0].ReferencedSchema = "other";
        Assert.Empty(Validate(doc));
    }

    [Fact]
    public void Snapshot_1_0_still_accepted()
    {
        var doc = TestData.Snapshot("k", "a");
        Assert.Empty(Validate(doc));
    }

    [Fact]
    public void Enriched_with_1_0_is_unsupported_kind()
    {
        var doc = TestData.Snapshot("k", "a");
        doc.Kind = SnapshotDocument.EnrichedDictionaryKind;
        Assert.Contains(Validate(doc), i => i.Code == "unsupported-kind");
    }

    [Theory]
    [InlineData("dangling-relation-reference")]
    [InlineData("relation-column-not-in-object")]
    [InlineData("relation-pair-incomplete")]
    [InlineData("duplicate-relation-key")]
    [InlineData("too-many-pairs")]
    [InlineData("too-many-relations")]
    [InlineData("too-many-enum-values")]
    [InlineData("duplicate-enum-value")]
    [InlineData("invalid-annotation")]
    [InlineData("status-not-allowed")]
    public void Enriched(string expectedCode)
    {
        var path = Path.Combine(ContractSchema.ContractsDir, "examples", "enriched-mysql.json");
        var doc = JsonSerializer.Deserialize<SnapshotDocument>(File.ReadAllText(path), SnapshotJson.Options)!;
        var limits = new SnapshotLimits();
        switch (expectedCode)
        {
            case "dangling-relation-reference":
                doc.Relations![0].To!.Name = "missing";
                break;
            case "relation-column-not-in-object":
                doc.Relations![0].ColumnPairs![0].From = "missing";
                break;
            case "relation-pair-incomplete":
                doc.Relations![0].ColumnPairs![0].To = null;
                break;
            case "duplicate-relation-key":
                doc.Relations!.Add(doc.Relations[0]);
                break;
            case "too-many-pairs":
                limits.MaxRelationPairs = 0;
                break;
            case "too-many-relations":
                limits.MaxRelations = 0;
                break;
            case "too-many-enum-values":
                limits.MaxEnumValues = 0;
                doc.Objects![0].Columns![0].Annotation!.EnumValues = [new() { Value = "A", Label = "A" }];
                break;
            case "duplicate-enum-value":
                doc.Objects![0].Columns![0].Annotation!.EnumValues =
                    [new() { Value = "A", Label = "A" }, new() { Value = "A", Label = "B" }];
                break;
            case "invalid-annotation":
                doc.Source!.Annotation!.DescriptionStatus = "invalid";
                break;
            case "status-not-allowed":
                doc.Kind = SnapshotDocument.TechnicalSnapshotKind;
                break;
        }
        Assert.Contains(Validate(doc, limits), i => i.Code == expectedCode);
    }
}
