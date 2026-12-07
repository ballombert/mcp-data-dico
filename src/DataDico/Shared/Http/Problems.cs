using Microsoft.AspNetCore.Mvc;
using DataDico.Shared.Contract;

namespace DataDico.Shared.Http;

public static class Problems
{
    public const string CorrelationHeader = "X-Correlation-Id";

    public static ProblemDetails Create(HttpContext context, int status, string code, string detail,
        IEnumerable<ValidationIssue>? errors = null, IDictionary<string, object?>? extra = null)
    {
        var problem = new ProblemDetails
        {
            Type = $"https://datadico.local/errors/{code}",
            Title = code,
            Status = status,
            Detail = detail,
            Instance = context.Request.Path,
        };
        problem.Extensions["code"] = code;
        problem.Extensions["correlationId"] = context.TraceIdentifier;
        if (errors is not null)
            problem.Extensions["errors"] = errors.Select(e => new { path = e.Path, code = e.Code, message = e.Message }).ToList();
        if (extra is not null)
            foreach (var (k, v) in extra) problem.Extensions[k] = v;
        return problem;
    }

    public static IResult Result(HttpContext context, int status, string code, string detail,
        IEnumerable<ValidationIssue>? errors = null, IDictionary<string, object?>? extra = null) =>
        Results.Json(Create(context, status, code, detail, errors, extra), statusCode: status, contentType: "application/problem+json");

    public static Task Write(HttpContext context, int status, string code, string detail) =>
        Result(context, status, code, detail).ExecuteAsync(context);
}

public sealed class CorrelationMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[Problems.CorrelationHeader].ToString();
        if (!string.IsNullOrEmpty(incoming) && incoming.Length <= 64 && incoming.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            context.TraceIdentifier = incoming;
        else
            context.TraceIdentifier = Guid.NewGuid().ToString("N");
        context.Response.Headers[Problems.CorrelationHeader] = context.TraceIdentifier;
        return next(context);
    }
}

public sealed class ProblemExceptionHandler(ILogger<ProblemExceptionHandler> logger) : Microsoft.AspNetCore.Diagnostics.IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is BadHttpRequestException bad)
        {
            await Problems.Result(context, bad.StatusCode, "invalid-request", "Requete invalide.").ExecuteAsync(context);
            return true;
        }
        logger.LogError("Erreur inattendue {ExceptionType} {CorrelationId}", exception.GetType().FullName, context.TraceIdentifier);
        await Problems.Result(context, 500, "unexpected", "Erreur inattendue. Consultez les journaux avec l'identifiant de correlation.").ExecuteAsync(context);
        return true;
    }
}
