using System.Text;
using DataDico.Shared.Contract;
using DataDico.Shared.Http;
using DataDico.Shared.Operations;

namespace DataDico.Features.Extraction.ExportSnapshot;

public static class ExportSnapshotEndpoints
{
    public static IEndpointRouteBuilder MapExportSnapshot(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/operations/{id:guid}/snapshot", (Guid id, HttpContext ctx, OperationRegistry registry, SnapshotStore store) =>
        {
            var op = registry.Find(id)?.ToSnapshot();
            if (op is null || op.State != OperationStates.Succeeded || !store.Exists(id))
                return Problems.Result(ctx, 404, "snapshot-not-available", "Aucun instantane disponible pour cette operation.");
            var stamp = (op.EndedAt ?? op.StartedAt).UtcDateTime.ToString("yyyyMMdd-HHmmss");
            return Results.File(store.OpenRead(id), "application/json", $"datadico-{Slug(op.SourceName)}-{stamp}.json");
        });
        return app;
    }

    internal static string Slug(string label)
    {
        var normalized = label.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in normalized)
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
            sb.Append(char.IsAsciiLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-');
        }
        var slug = string.Join('-', sb.ToString().Split('-', StringSplitOptions.RemoveEmptyEntries));
        return slug.Length == 0 ? "source" : slug[..Math.Min(slug.Length, 60)];
    }
}
