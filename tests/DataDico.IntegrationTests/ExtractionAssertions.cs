using DataDico.Shared.Contract;

namespace DataDico.IntegrationTests;

internal static class ExtractionAssertions
{
    private static readonly Lazy<Json.Schema.JsonSchema> Schema = new(() => Json.Schema.JsonSchema.FromText(
        File.ReadAllText(Path.Combine(RepoRoot, "docs", "contracts", "datadico-snapshot-1.0.schema.json"))));

    public static SnapshotObject Object(this List<SnapshotObject> objects, string schema, string name) =>
        Assert.Single(objects, o => o.Schema == schema && o.Name == name);

    public static SnapshotColumn Column(this SnapshotObject o, string name) => Assert.Single(o.Columns!, c => c.Name == name);

    /// <summary>Document complet valide par le validateur, le JSON Schema, et sans donnee metier ni secret.</summary>
    public static string AssertExportable(SnapshotDocument doc, params string[] forbidden)
    {
        Assert.Empty(new SnapshotValidator(new SnapshotLimits()).Validate(doc));
        var json = System.Text.Json.JsonSerializer.Serialize(doc, SnapshotJson.Options);
        foreach (var f in forbidden.Append("data-sentinel@example.com").Append("Valeur-Metier-Sentinelle"))
            Assert.DoesNotContain(f, json);
        var result = Schema.Value.Evaluate(System.Text.Json.JsonDocument.Parse(json).RootElement,
            new Json.Schema.EvaluationOptions { OutputFormat = Json.Schema.OutputFormat.List });
        Assert.True(result.IsValid, string.Join("\n", (result.Details ?? []).Where(d => d.Errors is { Count: > 0 })
            .SelectMany(d => d.Errors!.Select(e => $"{d.InstanceLocation}: {e.Value}"))));
        if (Environment.GetEnvironmentVariable("DATADICO_WRITE_EXAMPLES") == "1")
            File.WriteAllText(Path.Combine(RepoRoot, "docs", "contracts", "examples", $"{doc.Source!.Engine}.json"),
                System.Text.Json.JsonSerializer.Serialize(doc, new System.Text.Json.JsonSerializerOptions(SnapshotJson.Options) { WriteIndented = true }) + "\n");
        return json;
    }

    public static SnapshotDocument Document(string engine, string? database, string version, DataDico.Shared.Introspection.ExtractionResult r,
        IReadOnlyList<string> schemas) => new()
    {
        FormatVersion = "1.0", Kind = "technical-snapshot",
        Generator = new GeneratorInfo { Name = "datadico", Version = "0.1.0" },
        ExtractedAt = new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero),
        Source = new SnapshotSource { Key = $"example-{engine}", DisplayName = $"Exemple {engine}", Engine = engine, Database = database, ServerVersion = version },
        Scope = new SnapshotScope { Schemas = schemas.ToList(), Complete = r.Complete, Warnings = r.Warnings },
        Objects = r.Objects,
    };

    public static string RepoRoot
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DataDico.slnx"))) dir = dir.Parent;
            return dir!.FullName;
        }
    }
}
