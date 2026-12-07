using DataDico.Shared.Catalog;
using DataDico.Shared.Http;
using DataDico.Shared.Introspection;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Features.Sources.ListSchemas;

public static class ListSchemasEndpoints
{
    public static IEndpointRouteBuilder MapListSchemas(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/sources/{id:guid}/schemas", async (Guid id, HttpContext ctx, CatalogDbContext db,
            ConnectionSettingsFactory settingsFactory, IIntrospectorFactory introspectors, CancellationToken ct) =>
        {
            var source = await db.Sources.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);
            if (source is null) return Problems.Result(ctx, 404, "source-not-found", "Source inconnue.");
            try
            {
                var settings = settingsFactory.Create(source);
                var schemas = await introspectors.For(source.Engine).ListSchemasAsync(settings, ct);
                return Results.Ok(new { schemas = schemas.Select(s => new { name = s.Name, completenessProven = s.CompletenessProven }) });
            }
            catch (SourceException ex) when (ex.Category == SourceErrorCategories.NotConfigured)
            {
                return Problems.Result(ctx, 409, "source-not-configured", ex.Message);
            }
            catch (SourceException ex)
            {
                return Problems.Result(ctx, StatusCodes.Status502BadGateway, ex.Category, ex.Message,
                    extra: new Dictionary<string, object?> { ["providerErrorCode"] = ex.ProviderErrorCode });
            }
        });
        return app;
    }
}
