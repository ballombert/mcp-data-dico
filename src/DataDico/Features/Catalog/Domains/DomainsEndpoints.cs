using DataDico.Shared.Http;

namespace DataDico.Features.Catalog.Domains;

public static class DomainsEndpoints
{
    public static IEndpointRouteBuilder MapDomains(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/domains");
        group.MapGet("/export", async (HttpContext ctx, DomainExchange exchange, CancellationToken ct) =>
        {
            var document = await exchange.ExportAsync(ct);
            var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(
                document, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
            if (document.Domains!.Count > 10000 || bytes.Length > DomainExchange.MaxDocumentBytes)
                return Problems.Result(ctx, 409, "domains-export-too-large", "Les domaines depassent les limites d'export JSON.");
            return Results.File(bytes, "application/json", "domaines-datadico.json");
        });
        group.MapPost("/import", async (DomainExchangeDocument document, HttpContext ctx, DomainExchange exchange, CancellationToken ct) =>
        {
            var (added, error) = await exchange.ImportAsync(document, ct);
            return error is null ? Results.Ok(new { added }) : Problem(ctx, error);
        }).WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(DomainExchange.MaxDocumentBytes));
        group.MapGet("/", async (DomainsHandler handler, CancellationToken ct) => Results.Ok(await handler.ListAsync(ct)));
        group.MapGet("/objects/{objectId:long}", async (long objectId, DomainsHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.GetObjectDomainsAsync(objectId, ct)));
        group.MapPost("/", async (DomainUpsertRequest request, HttpContext ctx, DomainsHandler handler, CancellationToken ct) =>
        {
            var (domain, error) = await handler.CreateAsync(request, ct);
            return error is null ? Results.Ok(domain) : Problem(ctx, error);
        });
        group.MapPut("/{id:guid}", async (Guid id, DomainUpsertRequest request, HttpContext ctx, DomainsHandler handler, CancellationToken ct) =>
        {
            if (!ETags.TryReadIfMatch(ctx.Request, out var version))
                return Problems.Result(ctx, 428, "if-match-required", "En-tete If-Match obligatoire.");
            var (domain, error) = await handler.UpdateAsync(id, request, version, ct);
            return error is null ? Results.Ok(domain) : Problem(ctx, error);
        });
        group.MapDelete("/{id:guid}", async (Guid id, HttpContext ctx, DomainsHandler handler, CancellationToken ct) =>
            await handler.DeleteAsync(id, ct) is { } error ? Problem(ctx, error) : Results.NoContent());
        group.MapPut("/objects/{objectId:long}", async (long objectId, DomainAssignmentRequest request, HttpContext ctx, DomainsHandler handler, CancellationToken ct) =>
        {
            if (!ETags.TryReadIfMatch(ctx.Request, out var version))
                return Problems.Result(ctx, 428, "if-match-required", "En-tete If-Match obligatoire.");
            var error = await handler.SetObjectDomainsAsync(objectId, request.DomainIds, version, ct);
            return error is null ? Results.NoContent() : Problem(ctx, error);
        });
        group.MapPost("/bulk/{action}", async (string action, BulkDomainAssignmentRequest request, HttpContext ctx, DomainsHandler handler, CancellationToken ct) =>
        {
            if (action is not ("add" or "remove"))
                return Problems.Result(ctx, 400, "invalid-action", "Action attendue: add ou remove.");
            var (changed, error) = await handler.BulkAssignAsync(request, action == "add", ct);
            return error is null ? Results.Ok(new { changed }) : Problem(ctx, error);
        });
        group.MapPost("/merge", async (DomainMergeRequest request, HttpContext ctx, DomainsHandler handler, CancellationToken ct) =>
        {
            var error = await handler.MergeAsync(request, ct);
            return error is null ? Results.NoContent() : Problem(ctx, error);
        });
        return app;
    }

    private static IResult Problem(HttpContext ctx, DomainError error) =>
        Problems.Result(ctx, error.Status, error.Code, error.Message);
}
