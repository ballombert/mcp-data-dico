using DataDico.Shared.Mcp;
using ModelContextProtocol.AspNetCore;

namespace DataDico.Features.Mcp.HttpTransport;

public static class McpHttpEndpoints
{
    public static IServiceCollection AddDataDicoMcpHttp(this IServiceCollection services)
    {
        services.AddDataDicoMcpServer()
            .WithHttpTransport(options =>
            {
                options.SessionMode = HttpServerSessionMode.Stateless;
                options.EnableLegacySse = false;
            });
        return services;
    }

    public static IEndpointRouteBuilder MapDataDicoMcp(this IEndpointRouteBuilder app)
    {
        app.MapMcp("/mcp");
        return app;
    }
}
