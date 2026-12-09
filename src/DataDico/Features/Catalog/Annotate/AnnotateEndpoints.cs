using DataDico.Shared.Contract;
using DataDico.Shared.Http;

namespace DataDico.Features.Catalog.Annotate;

public static class AnnotateEndpoints
{
    public static IEndpointRouteBuilder MapAnnotate(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/catalog");
        group.MapGet("/sources/{id:guid}/annotation", (Guid id, HttpContext ctx, AnnotateHandler handler, CancellationToken ct) =>
            GetAsync(ctx, handler.GetSourceAsync(id, ct), "source-not-found"));
        group.MapPut("/sources/{id:guid}/annotation", (Guid id, SourceAnnotationRequest request, HttpContext ctx, AnnotateHandler handler, CancellationToken ct) =>
            PutAsync(ctx, request, AnnotationValidator.Validate(request), v =>
                handler.PutSourceAsync(id, request, v, ct), ct));
        group.MapGet("/objects/{id:long}/annotation", (long id, HttpContext ctx, AnnotateHandler handler, CancellationToken ct) =>
            GetAsync(ctx, handler.GetObjectAsync(id, ct), "object-not-found"));
        group.MapPut("/objects/{id:long}/annotation", (long id, ObjectAnnotationRequest request, HttpContext ctx, AnnotateHandler handler, CancellationToken ct) =>
            PutAsync(ctx, request, AnnotationValidator.Validate(request), v =>
                handler.PutObjectAsync(id, request, v, ct), ct));
        group.MapGet("/columns/{id:long}/annotation", (long id, HttpContext ctx, AnnotateHandler handler, CancellationToken ct) =>
            GetAsync(ctx, handler.GetColumnAsync(id, ct), "column-not-found"));
        group.MapPut("/columns/{id:long}/annotation", (long id, ColumnAnnotationRequest request, HttpContext ctx, AnnotateHandler handler, CancellationToken ct) =>
            PutAsync(ctx, request, AnnotationValidator.Validate(request), v =>
                handler.PutColumnAsync(id, request, v, ct), ct));
        return app;
    }

    private static async Task<IResult> GetAsync(HttpContext ctx, Task<AnnotationResponse?> task, string notFound)
    {
        var response = await task;
        if (response is null) return Problems.Result(ctx, 404, notFound, "Cible inconnue.");
        ETags.SetETag(ctx.Response, response.AnnotationVersion);
        return Results.Ok(response);
    }

    private static async Task<IResult> PutAsync(HttpContext ctx, SourceAnnotationRequest request,
        IReadOnlyList<ValidationIssue> issues, Func<long, Task<AnnotationWriteResult>> write, CancellationToken ct)
    {
        if (!ETags.TryReadIfMatch(ctx.Request, out var version))
            return Problems.Result(ctx, 428, "if-match-required", "En-tete If-Match obligatoire.");
        if (issues.Count > 0)
            return Problems.Result(ctx, 400, "validation-failed", "Annotation invalide.", issues);
        var result = await write(version);
        if (result.ErrorCode is null)
        {
            ETags.SetETag(ctx.Response, result.Version!.Value);
            return Results.Ok(result.Response);
        }
        var current = result.Response is null ? null : new Dictionary<string, object?>
        {
            ["current"] = result.Response.Annotation,
            ["currentVersion"] = result.Response.AnnotationVersion,
        };
        var detail = result.ErrorCode == "invalid-description-transition"
            ? "Retour a undocumented interdit apres annotation."
            : "Cible inconnue ou concurrence.";
        return Problems.Result(ctx, result.Status, result.ErrorCode, detail, extra: current);
    }
}
