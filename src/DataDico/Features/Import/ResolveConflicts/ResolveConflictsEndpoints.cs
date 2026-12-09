using DataDico.Shared.Http;

namespace DataDico.Features.Import.ResolveConflicts;

public static class ResolveConflictsEndpoints
{
    public static IEndpointRouteBuilder MapResolveConflicts(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/imports/{previewId:guid}/conflicts", (
            Guid previewId, string? type, int? page, int? pageSize, HttpContext ctx, ResolveConflictsHandler handler) =>
        {
            var result = handler.Get(previewId, type, page, pageSize);
            return Write(ctx, result);
        });
        app.MapPut("/api/imports/{previewId:guid}/resolutions", (
            Guid previewId, ResolutionRequest request, HttpContext ctx, ResolveConflictsHandler handler) =>
            Write(ctx, handler.Resolve(previewId, request)));
        return app;
    }

    private static IResult Write(HttpContext ctx, ConflictOutcome outcome) => outcome.ErrorCode is null
        ? Results.Ok(outcome.Body)
        : Problems.Result(ctx, outcome.Status, outcome.ErrorCode, outcome.ErrorMessage!, outcome.Issues);
}
