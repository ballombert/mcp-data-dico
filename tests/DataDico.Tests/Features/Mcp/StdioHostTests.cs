using DataDico.Features.Mcp.StdioHost;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace DataDico.Tests.Features.Mcp;

public class StdioHostTests
{
    [Fact]
    public void Stdio_host_registers_no_http_server_nor_ui()
    {
        var dataDir = Directory.CreateTempSubdirectory("datadico-stdio-host-").FullName;
        try
        {
            using var host = StdioHostBuilder.Build(new StdioOptions(dataDir));
            Assert.Null(host.Services.GetService<IServer>());
            Assert.Null(host.Services.GetService<IWebHostEnvironment>());
            Assert.Empty(host.Services.GetServices<EndpointDataSource>());
        }
        finally
        {
            Directory.Delete(dataDir, true);
        }
    }
}
