using DataDico.Shared.Http;
using DataDico.Shared.Contract;

namespace DataDico.Features.Import.ResolveConflicts;

public static class ResolveConflictsEndpoints
{
    public static IEndpointRouteBuilder MapResolveConflicts(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/imports/{previewId:guid}/conflicts", (
            Guid previewId, string? type, string? target, string? choice, string? sort, string? direction,
            int? page, int? pageSize, HttpContext ctx, ResolveConflictsHandler handler) =>
        {
            if (direction is not null && sort is null)
                return Problems.Result(ctx, 400, "validation-failed", "Sens de tri sans champ de tri.",
                    [new("direction", "invalid-sort", "Le sens exige un champ de tri.")]);
            var result = handler.Get(previewId, type, target, choice, sort, direction, page, pageSize);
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
