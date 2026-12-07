using DataDico.Shared.Catalog;
using DataDico.Shared.Contract;
using DataDico.Shared.Http;
using DataDico.Shared.Introspection;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Features.Extraction.ExtractSchema;

public sealed record ExtractionRequest(List<string>? Schemas);

public static class ExtractSchemaEndpoints
{
    public static IEndpointRouteBuilder MapExtractSchema(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/sources/{id:guid}/extractions", async (Guid id, ExtractionRequest? request, HttpContext ctx,
            CatalogDbContext db, ExtractSchemaHandler handler, SnapshotLimits limits, CancellationToken ct) =>
        {
            var schemas = request?.Schemas ?? [];
            var issues = new List<ValidationIssue>();
            if (schemas.Count == 0) issues.Add(new("schemas", "required", "Au moins un schema."));
            if (schemas.Count > limits.MaxSchemasPerExtraction)
                issues.Add(new("schemas", "too-many", $"{limits.MaxSchemasPerExtraction} schemas maximum."));
            if (schemas.Any(string.IsNullOrEmpty)) issues.Add(new("schemas", "invalid-value", "Nom de schema vide."));
            if (schemas.Distinct(StringComparer.Ordinal).Count() != schemas.Count)
                issues.Add(new("schemas", "duplicate", "Schemas en double."));
            if (issues.Count > 0) return Problems.Result(ctx, 400, "validation-failed", "Perimetre invalide.", issues);

            var source = await db.Sources.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);
            if (source is null) return Problems.Result(ctx, 404, "source-not-found", "Source inconnue.");
            try
            {
                var op = handler.Start(source, schemas);
                return Results.Accepted($"/api/operations/{op.Id}", new { operationId = op.Id });
            }
            catch (SourceException ex) when (ex.Category == SourceErrorCategories.NotConfigured)
            {
                return Problems.Result(ctx, 409, "source-not-configured", ex.Message);
            }
            catch (SourceException ex)
            {
                return Problems.Result(ctx, 409, ex.Category, ex.Message);
            }
        });
        return app;
    }
}
