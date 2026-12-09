using System.Text.Json;
using System.Text.Json.Nodes;
using DataDico.Shared.Catalog;
using DataDico.Shared.Http;
using DataDico.Shared.Secrets;
using Microsoft.EntityFrameworkCore;

namespace DataDico.Features.Sources.DeclareSource;

public static class DeclareSourceEndpoints
{
    private static readonly string[] ForbiddenFields = ["password", "pwd", "connectionString"];
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static IEndpointRouteBuilder MapDeclareSource(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sources");
        group.MapGet("", List);
        group.MapGet("/{id:guid}", Get);
        group.MapPost("", Create);
        group.MapPut("/{id:guid}", Update);
        return app;
    }

    private static async Task<IResult> List(CatalogDbContext db, ISecretResolver secrets, CancellationToken ct)
    {
        var sources = await db.Sources.AsNoTracking().ToListAsync(ct);
        var counts = await CountsAsync(db, ct);
        return Results.Ok(sources
            .OrderBy(s => s.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .Select(s => SourceResponse.From(s, counts.GetValueOrDefault(s.Id), secrets)));
    }

    private static async Task<IResult> Get(Guid id, HttpContext ctx, CatalogDbContext db, ISecretResolver secrets, CancellationToken ct)
    {
        var source = await db.Sources.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);
        if (source is null) return NotFound(ctx);
        return Results.Ok(SourceResponse.From(source, await CountAsync(db, id, ct), secrets));
    }

    private static async Task<IResult> Create(HttpContext ctx, CatalogDbContext db, ISecretResolver secrets, TimeProvider time, CancellationToken ct)
    {
        var (request, error) = await ReadAsync(ctx, ct);
        if (error is not null) return error;

        var now = time.GetUtcNow();
        var source = new Source { CreatedAt = now, UpdatedAt = now };
        Apply(source, request!);
        source.DescriptionStatus = string.IsNullOrWhiteSpace(source.Description)
            ? DataDico.Shared.Catalog.Annotations.DescriptionStatus.Undocumented
            : DataDico.Shared.Catalog.Annotations.DescriptionStatus.Documented;
        db.Sources.Add(source);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/sources/{source.Id}", SourceResponse.From(source, 0, secrets));
    }

    private static async Task<IResult> Update(Guid id, HttpContext ctx, CatalogDbContext db, ISecretResolver secrets, TimeProvider time, CancellationToken ct)
    {
        var (request, error) = await ReadAsync(ctx, ct, update: true);
        if (error is not null) return error;
        var source = await db.Sources.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (source is null) return NotFound(ctx);

        var count = await CountAsync(db, id, ct);
        if (request!.Engine != source.Engine && await db.CatalogObjects.AnyAsync(o => o.SourceId == id, ct))
            return Problems.Result(ctx, StatusCodes.Status409Conflict, "engine-change-forbidden",
                "Le moteur ne peut pas changer : des objets sont deja catalogues pour cette source.");

        Apply(source, request, update: true);
        source.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return Results.Ok(SourceResponse.From(source, count, secrets));
    }

    private static void Apply(Source s, SourceRequest r, bool update = false)
    {
        s.DisplayName = r.DisplayName!.Trim();
        if (!update)
            s.Description = string.IsNullOrWhiteSpace(r.Description) ? null : r.Description.Trim();
        s.Engine = r.Engine!;
        s.Host = Blank(r.Host);
        s.Port = r.Port;
        s.Database = Blank(r.Database);
        s.Username = Blank(r.Username);
        s.SecretRef = Blank(r.SecretRef);
        s.Encrypt = r.Encrypt ?? true;
        s.TrustServerCertificate = r.TrustServerCertificate ?? false;
    }

    private static string? Blank(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private static async Task<(SourceRequest?, IResult?)> ReadAsync(HttpContext ctx, CancellationToken ct, bool update = false)
    {
        JsonObject? body;
        try
        {
            body = await JsonNode.ParseAsync(ctx.Request.Body, cancellationToken: ct) as JsonObject;
        }
        catch (JsonException)
        {
            body = null;
        }
        if (body is null)
            return (null, Problems.Result(ctx, 400, "invalid-request", "Corps JSON objet attendu."));

        if (body.Select(p => p.Key).Any(k => ForbiddenFields.Contains(k, StringComparer.OrdinalIgnoreCase)))
            return (null, Problems.Result(ctx, 400, "secret-in-request",
                "Les secrets ne sont jamais transmis a l'application : utilisez secretRef."));

        SourceRequest? request;
        try
        {
            request = body.Deserialize<SourceRequest>(Json);
        }
        catch (JsonException)
        {
            return (null, Problems.Result(ctx, 400, "validation-failed", "Types de champs invalides."));
        }
        if (update) request!.Description = null;
        var issues = SourceRequestValidator.Validate(request!);
        return issues.Count > 0
            ? (null, Problems.Result(ctx, 400, "validation-failed", "Requete invalide.", issues))
            : (request, null);
    }

    private static IResult NotFound(HttpContext ctx) =>
        Problems.Result(ctx, StatusCodes.Status404NotFound, "source-not-found", "Source inconnue.");

    private static Task<int> CountAsync(CatalogDbContext db, Guid id, CancellationToken ct) =>
        db.CatalogObjects.CountAsync(o => o.SourceId == id && o.Status == CatalogStatus.Active, ct);

    private static async Task<Dictionary<Guid, int>> CountsAsync(CatalogDbContext db, CancellationToken ct) =>
        await db.CatalogObjects.Where(o => o.Status == CatalogStatus.Active)
            .GroupBy(o => o.SourceId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);
}
