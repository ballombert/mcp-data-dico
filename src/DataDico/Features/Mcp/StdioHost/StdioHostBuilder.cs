using DataDico.Shared.Catalog;
using DataDico.Shared.Mcp;
using Microsoft.Extensions.Hosting;

namespace DataDico.Features.Mcp.StdioHost;

public static class StdioHostBuilder
{
    public static IHost Build(StdioOptions options)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = [],
            ContentRootPath = AppContext.BaseDirectory,
            EnvironmentName = Environments.Production,
        });
        builder.Logging.ClearProviders();
        builder.Logging.AddConsole(console =>
            console.LogToStandardErrorThreshold = LogLevel.Trace);
        if (string.IsNullOrWhiteSpace(
                builder.Configuration["Logging:LogLevel:Microsoft.EntityFrameworkCore"]))
        {
            builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
        }

        var dataDir = DataDico.Features.Hosting.Startup.DataDirectory.Resolve(options.DataDir);
        var paths = DataDico.Features.Hosting.Startup.DataDirectory.Ensure(dataDir);
        builder.Services.AddSingleton(paths);
        builder.Services.AddCatalog(paths.DataDir);
        builder.Services.AddDataDicoMcpServer().WithStdioServerTransport();
        builder.Services.Configure<HostOptions>(host =>
            host.ShutdownTimeout = TimeSpan.FromSeconds(5));
        return builder.Build();
    }
}
