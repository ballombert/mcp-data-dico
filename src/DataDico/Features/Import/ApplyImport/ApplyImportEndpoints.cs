using System.Text.Json;
using DataDico.Shared.Http;

namespace DataDico.Features.Import.ApplyImport;

public static class ApplyImportEndpoints
{
    public static IEndpointRouteBuilder MapApplyImport(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/imports/{previewId:guid}/apply", async (Guid previewId, HttpContext ctx, ApplyImportHandler handler, CancellationToken ct) =>
        {
            long? version = null;
            if (ctx.Request.ContentType?.Contains("application/json", StringComparison.OrdinalIgnoreCase) == true)
            {
                try
                {
                    var body = await ctx.Request.ReadFromJsonAsync<ApplyRequest>(ct);
                    version = body?.PreviewVersion;
                }
                catch (JsonException)
                {
                    return Problems.Result(ctx, 400, "validation-failed", "Corps d'application invalide.");
                }
            }
            var outcome = await handler.HandleAsync(previewId, version, ct);
            return outcome.ErrorCode is null
                ? Results.Ok(outcome.Body)
                : Problems.Result(ctx, outcome.Status, outcome.ErrorCode, outcome.ErrorMessage!, extra: outcome.Extra);
        });
        return app;
    }

    private sealed record ApplyRequest(long? PreviewVersion);
}
