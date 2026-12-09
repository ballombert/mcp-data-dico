using System.Text.Json;
using DataDico.Shared.Contract;
using DataDico.Shared.Http;
using DataDico.Shared.Operations;
using DataDico.Shared.Sync;

namespace DataDico.Features.Import.PreviewImport;

public static class PreviewImportEndpoints
{
    private sealed record JsonPreviewRequest(Guid? SnapshotOperationId, string? Resolution, Guid? TargetSourceId);

    public static IEndpointRouteBuilder MapPreviewImport(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/imports/preview", async (HttpContext ctx, PreviewImportHandler handler, SnapshotLimits limits,
            OperationRegistry registry, SnapshotStore store, CancellationToken ct) =>
        {
            Stream content;
            string? resolution;
            Guid? target;

            if (ctx.Request.HasFormContentType)
            {
                var form = await ctx.Request.ReadFormAsync(ct);
                var file = form.Files.GetFile("file");
                if (file is null) return Problems.Result(ctx, 400, "validation-failed", "Champ file attendu.");
                if (file.Length > limits.MaxImportBytes)
                    return Problems.Result(ctx, 413, "file-too-large", $"Fichier limite a {limits.MaxImportBytes / 1024 / 1024} Mo.");
                content = file.OpenReadStream();
                resolution = NullIfEmpty(form["resolution"]);
                target = Guid.TryParse(form["targetSourceId"], out var t) ? t : null;
            }
            else
            {
                JsonPreviewRequest? body;
                try
                {
                    body = await ctx.Request.ReadFromJsonAsync<JsonPreviewRequest>(ct);
                }
                catch (JsonException)
                {
                    body = null;
                }
                if (body?.SnapshotOperationId is not { } opId)
                    return Problems.Result(ctx, 400, "validation-failed", "Fichier multipart ou snapshotOperationId attendu.");
                var op = registry.Find(opId)?.ToSnapshot();
                if (op is null || op.State != OperationStates.Succeeded || !store.Exists(opId))
                    return Problems.Result(ctx, 404, "snapshot-not-available", "Aucun instantane disponible pour cette operation.");
                content = store.OpenRead(opId);
                resolution = NullIfEmpty(body.Resolution);
                target = body.TargetSourceId;
            }

            await using (content)
            {
                var outcome = await handler.HandleAsync(content, resolution, target, ct);
                return outcome.ErrorCode is null
                    ? Results.Ok(outcome.Body)
                    : Problems.Result(ctx, outcome.Status, outcome.ErrorCode, outcome.ErrorMessage!, outcome.Issues);
            }
        }).DisableAntiforgery();

        app.MapDelete("/api/imports/{previewId:guid}", (Guid previewId, PreviewStore previews) =>
        {
            previews.Remove(previewId);
            return Results.NoContent();
        });
        return app;
    }

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
