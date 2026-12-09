using System.IO.Pipelines;
using DataDico.Shared.Mcp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace DataDico.Tests.Support;

public sealed class McpInMemory : IAsyncDisposable
{
    private readonly Pipe _clientToServer;
    private readonly Pipe _serverToClient;
    private readonly IHost _host;

    private McpInMemory(Pipe clientToServer, Pipe serverToClient, IHost host, McpClient client)
    {
        _clientToServer = clientToServer;
        _serverToClient = serverToClient;
        _host = host;
        Client = client;
    }

    public McpClient Client { get; }

    public static async Task<McpInMemory> CreateAsync(
        CancellationToken cancellationToken = default,
        Action<IServiceCollection>? configureServices = null)
    {
        var clientToServer = new Pipe();
        var serverToClient = new Pipe();
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { Args = [] });
        builder.Logging.ClearProviders();
        configureServices?.Invoke(builder.Services);
        builder.Services.AddDataDicoMcpServer()
            .WithStreamServerTransport(
                clientToServer.Reader.AsStream(),
                serverToClient.Writer.AsStream());
        var host = builder.Build();
        await host.StartAsync(cancellationToken);
        var transport = new StreamClientTransport(
            clientToServer.Writer.AsStream(),
            serverToClient.Reader.AsStream());
        var client = await McpClient.CreateAsync(transport, cancellationToken: cancellationToken);
        return new McpInMemory(clientToServer, serverToClient, host, client);
    }

    public async ValueTask DisposeAsync()
    {
        await Client.DisposeAsync();
        await _host.StopAsync();
        _host.Dispose();
        await _clientToServer.Writer.CompleteAsync();
        await _clientToServer.Reader.CompleteAsync();
        await _serverToClient.Writer.CompleteAsync();
        await _serverToClient.Reader.CompleteAsync();
    }

}
