using Json.Schema;

namespace DataDico.Tests.Infrastructure;

public static class ContractSchema
{
    public static string RepoRoot
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DataDico.slnx"))) dir = dir.Parent;
            return dir?.FullName ?? throw new InvalidOperationException("Racine du depot introuvable.");
        }
    }

    public static string ContractsDir => Path.Combine(RepoRoot, "docs", "contracts");

    private static readonly Lazy<JsonSchema> Schema = new(() =>
        JsonSchema.FromText(File.ReadAllText(Path.Combine(ContractsDir, "datadico-snapshot-1.0.schema.json"))));
    private static readonly Lazy<JsonSchema> EnrichedSchema = new(() =>
        JsonSchema.FromText(File.ReadAllText(Path.Combine(ContractsDir, "datadico-1.1.schema.json"))));

    public static EvaluationResults Evaluate(string json)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var enriched = doc.RootElement.TryGetProperty("kind", out var kind) &&
                       kind.GetString() == "enriched-dictionary";
        return (enriched ? EnrichedSchema.Value : Schema.Value).Evaluate(doc.RootElement,
            new EvaluationOptions { OutputFormat = OutputFormat.List, RequireFormatValidation = true });
    }

    public static void AssertValid(string json)
    {
        var result = Evaluate(json);
        Assert.True(result.IsValid, string.Join("\n", (result.Details ?? []).Where(d => d.Errors is { Count: > 0 })
            .SelectMany(d => d.Errors!.Select(e => $"{d.InstanceLocation}: {e.Value}"))));
    }
}
