using System.Text;
using DataDico.Features.Extraction.ExportSnapshot;
using DataDico.Shared.Contract;
using DataDico.Shared.Http;

namespace DataDico.Features.Export.ExportDictionary;

public static class ExportDictionaryEndpoints
{
    public static IEndpointRouteBuilder MapExportDictionary(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/sources/{id:guid}/dictionary", async (Guid id, HttpContext ctx,
            ExportDictionaryHandler handler, CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(id, ct);
            if (result.ErrorCode is not null)
                return Problems.Result(ctx, result.Status, result.ErrorCode,
                    result.Status == 404 ? "Source introuvable." : "Le catalogue depasse les limites d'export.");
            var stamp = result.Document!.ExportedAt!.Value.UtcDateTime.ToString("yyyyMMdd-HHmmss");
            var slug = ExportSnapshotEndpoints.Slug(result.SourceName!);
            ctx.Response.Headers.ContentDisposition = $"attachment; filename=\"datadico-dict-{slug}-{stamp}.json\"";
            ctx.Response.ContentType = "application/json";
            await SnapshotJson.WriteAsync(ctx.Response.Body, result.Document, ct);
            return Results.Empty;
        });
        return app;
    }
}
