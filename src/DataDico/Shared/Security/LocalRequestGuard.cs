using System.Net;
using DataDico.Shared.Http;
using Microsoft.Net.Http.Headers;

namespace DataDico.Shared.Security;

public sealed class LocalRequestGuard(RequestDelegate next)
{
    public const string CsrfHeader = "X-DataDico-Request";
    private static readonly string[] AllowedHosts = ["localhost", "127.0.0.1", "[::1]"];

    public async Task InvokeAsync(HttpContext context)
    {
        var isMcp = context.Request.Path.StartsWithSegments("/mcp");
        var remote = context.Connection.RemoteIpAddress;
        if (remote is not null && !IPAddress.IsLoopback(remote))
        {
            await Problems.Write(context, StatusCodes.Status403Forbidden, "non-local-client", "Acces reserve au poste local.");
            return;
        }

        if (!IsAllowedHost(context.Request.Host))
        {
            await Problems.Write(context, StatusCodes.Status400BadRequest, "invalid-host", "En-tete Host non autorise.");
            return;
        }

        if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method)
            && !HttpMethods.IsOptions(context.Request.Method))
        {
            var origin = context.Request.Headers.Origin.ToString();
            if (!string.IsNullOrEmpty(origin) && !IsSameOrigin(origin, context.Request))
            {
                await Problems.Write(context, StatusCodes.Status403Forbidden, "foreign-origin", "Origine non autorisee.");
                return;
            }
            if (isMcp)
            {
                if (HttpMethods.IsPost(context.Request.Method)
                    && !IsApplicationJson(context.Request.ContentType))
                {
                    await Problems.Write(context, StatusCodes.Status415UnsupportedMediaType,
                        "unsupported-media-type", "Type de contenu non pris en charge.");
                    return;
                }
            }
            else if (context.Request.Headers[CsrfHeader] != "1")
            {
                await Problems.Write(context, StatusCodes.Status403Forbidden, "missing-request-header", $"En-tete {CsrfHeader} requis.");
                return;
            }
        }

        await next(context);
    }

    private static bool IsAllowedHost(HostString host) =>
        host.HasValue && AllowedHosts.Contains(host.Host, StringComparer.OrdinalIgnoreCase);

    private static bool IsSameOrigin(string origin, HttpRequest request) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var uri)
        && uri.Scheme == request.Scheme
        && AllowedHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase)
        && uri.Port == (request.Host.Port ?? (request.Scheme == "https" ? 443 : 80));

    private static bool IsApplicationJson(string? contentType) =>
        MediaTypeHeaderValue.TryParse(contentType, out var mediaType)
        && mediaType.MediaType.Equals("application/json", StringComparison.OrdinalIgnoreCase);
}
