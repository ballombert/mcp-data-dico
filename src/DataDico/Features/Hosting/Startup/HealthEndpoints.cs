using DataDico.Shared.Catalog;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Features.Hosting.Startup;

public static class HealthEndpoints
{
    public static string Version =>
        typeof(HealthEndpoints).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "0.0.0";

    public static IEndpointRouteBuilder MapHealth(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/health", (CatalogDbContext db) => Results.Ok(new
        {
            status = "ok",
            version = Version,
            catalogSchemaVersion = db.Database.GetMigrations().LastOrDefault(),
        }));
        return app;
    }
}
