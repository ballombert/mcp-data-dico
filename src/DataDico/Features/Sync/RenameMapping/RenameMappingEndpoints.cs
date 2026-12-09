using DataDico.Shared.Http;

namespace DataDico.Features.Sync.RenameMapping;

public static class RenameMappingEndpoints
{
    public static IEndpointRouteBuilder MapRenameMapping(this IEndpointRouteBuilder app)
    {
        app.MapPut("/api/imports/{previewId:guid}/renames",
            async (Guid previewId, RenameRequest? request, HttpContext ctx, RenameMappingHandler handler,
                CancellationToken ct) =>
            {
                var result = await handler.ReplaceAsync(previewId, request, ct);
                return result.ErrorCode is null
                    ? Results.Ok(result.Body)
                    : Problems.Result(ctx, result.Status, result.ErrorCode, result.ErrorMessage!, result.Issues);
            });
        return app;
    }
}
