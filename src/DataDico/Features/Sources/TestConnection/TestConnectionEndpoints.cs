using DataDico.Shared.Catalog;
using DataDico.Shared.Http;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Features.Sources.TestConnection;

public static class TestConnectionEndpoints
{
    public static IEndpointRouteBuilder MapTestConnection(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/sources/{id:guid}/test", async (Guid id, HttpContext ctx, CatalogDbContext db,
            TestConnectionHandler handler, CancellationToken ct) =>
        {
            var source = await db.Sources.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);
            return source is null
                ? Problems.Result(ctx, 404, "source-not-found", "Source inconnue.")
                : Results.Ok(await handler.HandleAsync(source, ct));
        });
        return app;
    }
}
