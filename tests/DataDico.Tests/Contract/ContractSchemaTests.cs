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
    public void Foreign_key_to_schema_outside_scope_is_allowed()
    {
        var doc = TestData.Snapshot("k", "a");
        doc.Objects![1].ForeignKeys![0].ReferencedSchema = "other";
        Assert.Empty(Validate(doc));
    }
}
