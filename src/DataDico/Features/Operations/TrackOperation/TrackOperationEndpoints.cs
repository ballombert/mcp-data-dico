using DataDico.Shared.Http;
using DataDico.Shared.Operations;

namespace DataDico.Features.Operations.TrackOperation;

public static class TrackOperationEndpoints
{
    public static IEndpointRouteBuilder MapTrackOperation(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/operations");
        group.MapGet("", (Guid? sourceId, OperationRegistry registry) => Results.Ok(registry.List(sourceId)));
        group.MapGet("/{id:guid}", (Guid id, HttpContext ctx, OperationRegistry registry) =>
            registry.Find(id) is { } op
                ? Results.Ok(op.ToSnapshot())
                : Problems.Result(ctx, 404, "operation-not-found", "Operation inconnue."));
        group.MapPost("/{id:guid}/cancel", (Guid id, HttpContext ctx, OperationRegistry registry) =>
        {
            if (registry.Find(id) is not { } op)
                return Problems.Result(ctx, 404, "operation-not-found", "Operation inconnue.");
            var finalState = registry.Cancel(op);
            return finalState is null
                ? Results.Accepted($"/api/operations/{id}", op.ToSnapshot())
                : Problems.Result(ctx, 409, "operation-already-finished", "L'operation est deja terminee.",
                    extra: new Dictionary<string, object?> { ["state"] = finalState });
        });
        return app;
    }
}
