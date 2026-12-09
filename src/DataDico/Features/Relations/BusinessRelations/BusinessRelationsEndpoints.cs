using DataDico.Shared.Http;

namespace DataDico.Features.Relations.BusinessRelations;

public static class BusinessRelationsEndpoints
{
    public static IEndpointRouteBuilder MapBusinessRelations(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/relations");
        group.MapGet("", async (Guid? sourceId, long? objectId, string? status, int page = 1, int pageSize = 25,
            HttpContext ctx = null!, BusinessRelationsHandler handler = null!, CancellationToken ct = default) =>
        {
            var query = new RelationQuery(sourceId, objectId, status ?? "all", page, pageSize);
            if (!BusinessRelationsHandler.ValidateList(query, out var detail))
                return Problems.Result(ctx, 400, "validation-failed", detail);
            return Results.Ok(await handler.ListAsync(query, ct));
        });
        group.MapGet("/{id:guid}", async (Guid id, HttpContext ctx, BusinessRelationsHandler handler, CancellationToken ct) =>
        {
            var response = await handler.GetAsync(id, ct);
            if (response is null) return Problems.Result(ctx, 404, "relation-not-found", "Relation inconnue.");
            ETags.SetETag(ctx.Response, response.Version);
            return Results.Ok(response);
        });
        group.MapPost("", async (RelationRequest request, HttpContext ctx, RelationValidator validator,
            BusinessRelationsHandler handler, CancellationToken ct) =>
        {
            var validation = await validator.ValidateAsync(request, ct);
            if (validation.Issues.Count > 0)
                return Problems.Result(ctx, 400, "validation-failed", "Relation invalide.", validation.Issues);
            var result = await handler.CreateAsync(request, validation, ct);
            if (result.ErrorCode is not null)
                return Problems.Result(ctx, result.Status, result.ErrorCode,
                    "Une relation identique existe deja.", extra: result.ExistingId is { } id
                        ? new Dictionary<string, object?> { ["existingId"] = id } : null);
            ETags.SetETag(ctx.Response, result.Response!.Version);
            return Results.Created($"/api/relations/{result.Response.Id}", result.Response);
        });
        group.MapPut("/{id:guid}", async (Guid id, RelationRequest request, HttpContext ctx, RelationValidator validator,
            BusinessRelationsHandler handler, CancellationToken ct) =>
        {
            if (!ETags.TryReadIfMatch(ctx.Request, out var version))
                return Problems.Result(ctx, 428, "if-match-required", "En-tete If-Match obligatoire.");
            var validation = await validator.ValidateAsync(request, ct);
            if (validation.Issues.Count > 0)
                return Problems.Result(ctx, 400, "validation-failed", "Relation invalide.", validation.Issues);
            return await WriteAsync(id, handler.UpdateAsync(id, request, validation, version, ct), ctx);
        });
        group.MapDelete("/{id:guid}", async (Guid id, HttpContext ctx, BusinessRelationsHandler handler, CancellationToken ct) =>
        {
            if (!ETags.TryReadIfMatch(ctx.Request, out var version))
                return Problems.Result(ctx, 428, "if-match-required", "En-tete If-Match obligatoire.");
            return await WriteAsync(id, handler.DeleteAsync(id, version, ct), ctx);
        });
        return app;
    }

    private static async Task<IResult> WriteAsync(Guid id, Task<RelationWriteResult> operation, HttpContext ctx)
    {
        var result = await operation;
        if (result.ErrorCode is null)
        {
            if (result.Status == 204) return Results.NoContent();
            ETags.SetETag(ctx.Response, result.Response!.Version);
            return Results.Ok(result.Response);
        }
        var extra = new Dictionary<string, object?>();
        if (result.Response is not null)
        {
            extra["current"] = result.Response;
            extra["currentVersion"] = result.Response.Version;
        }
        if (result.ExistingId is { } existingId) extra["existingId"] = existingId;
        var detail = result.ErrorCode switch
        {
            "relation-not-found" => "Relation inconnue.",
            "annotation-conflict" => "La relation a change.",
            "relation-duplicate" => "Une relation identique existe deja.",
            _ => "Relation invalide.",
        };
        return Problems.Result(ctx, result.Status, result.ErrorCode, detail, extra: extra);
    }
}
