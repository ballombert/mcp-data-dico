using Microsoft.Extensions.FileProviders;
using Microsoft.Net.Http.Headers;

namespace DataDico.Features.Hosting.EmbeddedUi;

public static class EmbeddedUiEndpoints
{
    private const string NotBuilt = "Interface non construite : executer npm run build";

    internal static IFileProvider? CreateProvider()
    {
        try
        {
            var provider = new ManifestEmbeddedFileProvider(typeof(EmbeddedUiEndpoints).Assembly, "wwwroot");
            return provider.GetFileInfo("index.html").Exists ? provider : null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    public static IApplicationBuilder UseEmbeddedUi(this WebApplication app)
    {
        var provider = CreateProvider();
        ((IApplicationBuilder)app).Properties["DataDico.UiProvider"] = provider;
        if (provider is null) return app;
        return app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = provider,
            OnPrepareResponse = ctx =>
            {
                ctx.Context.Response.Headers[HeaderNames.CacheControl] =
                    ctx.Context.Request.Path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable" : "no-cache";
            },
        });
    }

    public static IEndpointRouteBuilder MapEmbeddedUiFallback(this WebApplication app)
    {
        var provider = ((IApplicationBuilder)app).Properties["DataDico.UiProvider"] as IFileProvider;
        app.MapMethods("/{**path}", ["GET", "HEAD"], async (HttpContext ctx) =>
        {
            if (ctx.Request.Path.StartsWithSegments("/mcp"))
                return Results.NotFound();
            if (provider is null)
                return Results.Text(NotBuilt, "text/plain; charset=utf-8", statusCode: StatusCodes.Status503ServiceUnavailable);
            var accept = ctx.Request.Headers.Accept.ToString();
            if (ctx.Request.Path.Value is not ("/" or "") && !accept.Contains("text/html", StringComparison.OrdinalIgnoreCase))
                return Results.NotFound();
            var index = provider.GetFileInfo("index.html");
            ctx.Response.Headers[HeaderNames.CacheControl] = "no-cache";
            await using var stream = index.CreateReadStream();
            using var reader = new StreamReader(stream);
            return Results.Content(await reader.ReadToEndAsync(), "text/html; charset=utf-8");
        }).WithOrder(int.MaxValue);
        return app;
    }
}
