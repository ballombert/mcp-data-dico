using DataDico.Shared.Http;

namespace DataDico.Features.Import.ApplyImport;

public static class ApplyImportEndpoints
{
    public static IEndpointRouteBuilder MapApplyImport(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/imports/{previewId:guid}/apply", async (Guid previewId, HttpContext ctx, ApplyImportHandler handler, CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(previewId, ct);
            return outcome.ErrorCode is null
                ? Results.Ok(outcome.Body)
                : Problems.Result(ctx, outcome.Status, outcome.ErrorCode, outcome.ErrorMessage!);
        });
        return app;
    }
}
