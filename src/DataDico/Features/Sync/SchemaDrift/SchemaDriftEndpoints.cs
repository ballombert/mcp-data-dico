using DataDico.Shared.Http;

namespace DataDico.Features.Sync.SchemaDrift;

public static class SchemaDriftEndpoints
{
    public static IEndpointRouteBuilder MapSchemaDrift(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/imports/{previewId:guid}/changes", (
            Guid previewId, string? change, string? code, string? schema, bool? annotatedOnly, int? page, int? pageSize,
            HttpContext ctx, SchemaDriftHandler handler) =>
        {
            var outcome = handler.Get(previewId, change, code, schema, annotatedOnly ?? false, page, pageSize);
            return outcome.ErrorCode is null
                ? Results.Ok(outcome.Body)
                : Problems.Result(ctx, outcome.Status, outcome.ErrorCode, outcome.ErrorMessage!, outcome.Issues);
        });
        return app;
    }
}
