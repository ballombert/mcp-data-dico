using DataDico.Shared.Http;
using DataDico.Shared.Contract;

namespace DataDico.Features.Sync.SchemaDrift;

public static class SchemaDriftEndpoints
{
    public static IEndpointRouteBuilder MapSchemaDrift(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/imports/{previewId:guid}/changes", (
            Guid previewId, string? change, string? code, string? schema, bool? annotatedOnly, int? page, int? pageSize,
            string? search, string? kind, string? sort, string? direction,
            HttpContext ctx, SchemaDriftHandler handler) =>
        {
            if (direction is not null && sort is null)
                return Problems.Result(ctx, 400, "validation-failed", "Sens de tri sans champ de tri.",
                    [new("direction", "invalid-sort", "Le sens exige un champ de tri.")]);
            var outcome = handler.Get(previewId, change, code, schema, annotatedOnly ?? false, page, pageSize,
                search, kind, sort, direction);
            return outcome.ErrorCode is null
                ? Results.Ok(outcome.Body)
                : Problems.Result(ctx, outcome.Status, outcome.ErrorCode, outcome.ErrorMessage!, outcome.Issues);
        });
        app.MapGet("/api/imports/{previewId:guid}/changes/rows", (
            Guid previewId, string? @object, string? column, string? change, bool? annotatedOnly,
            string? sort, string? direction, int? page, int? pageSize, HttpContext ctx, SchemaDriftHandler handler) =>
        {
            if (direction is not null && sort is null)
                return Problems.Result(ctx, 400, "validation-failed", "Sens de tri sans champ de tri.",
                    [new("direction", "invalid-sort", "Le sens exige un champ de tri.")]);
            var outcome = handler.GetRows(previewId, @object, column, change, annotatedOnly ?? false,
                sort, direction, page, pageSize);
            return outcome.ErrorCode is null
                ? Results.Ok(outcome.Body)
                : Problems.Result(ctx, outcome.Status, outcome.ErrorCode, outcome.ErrorMessage!, outcome.Issues);
        });
        return app;
    }
}
