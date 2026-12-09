using DataDico.Shared.Catalog;
using DataDico.Shared.Http;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Features.Catalog.BrowseCatalog;

public static class BrowseCatalogEndpoints
{
    public static IEndpointRouteBuilder MapBrowseCatalog(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/catalog");
        group.MapGet("/search", async (HttpContext ctx, SearchCatalogHandler handler, string? q, Guid? sourceId, string? schema,
            string? kind, string? filter, int? page, int? pageSize, CancellationToken ct) =>
        {
            var query = new SearchQuery(q, sourceId, schema, NullIfEmpty(kind), NullIfEmpty(ctx.Request.Query["domain"]),
                NullIfEmpty(filter), page ?? 1, pageSize ?? 25, NullIfEmpty(ctx.Request.Query["sort"]),
                NullIfEmpty(ctx.Request.Query["direction"]), NullIfEmpty(ctx.Request.Query["schemaContains"]),
                ctx.Request.Query["includeDomainDescendants"].ToString().Equals("true", StringComparison.OrdinalIgnoreCase));
            var issues = SearchCatalogHandler.Validate(query);
            return issues.Count > 0
                ? Problems.Result(ctx, 400, "validation-failed", "Parametres de recherche invalides.", issues)
                : Results.Ok(await handler.HandleAsync(query, ct));
        });

        group.MapGet("/schemas", async (Guid? sourceId, CatalogDbContext db, CancellationToken ct) =>
        {
            var query = db.CatalogObjects.AsNoTracking().Where(o => o.Status == CatalogStatus.Active);
            if (sourceId is { } sid) query = query.Where(o => o.SourceId == sid);
            var rows = await query.GroupBy(o => new { o.SourceId, o.Schema })
                .Select(g => new { g.Key.SourceId, g.Key.Schema, ObjectCount = g.Count() }).ToListAsync(ct);
            return Results.Ok(rows.OrderBy(r => r.SourceId).ThenBy(r => r.Schema, StringComparer.Ordinal)
                .Select(r => new { sourceId = r.SourceId, schema = r.Schema, objectCount = r.ObjectCount }));
        });

        group.MapGet("/objects/{id:long}", async (long id, HttpContext ctx, GetObjectHandler handler, CancellationToken ct) =>
            await handler.HandleAsync(id, ct) is { } body
                ? Results.Ok(body)
                : Problems.Result(ctx, 404, "object-not-found", "Objet inconnu."));
        return app;
    }

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
