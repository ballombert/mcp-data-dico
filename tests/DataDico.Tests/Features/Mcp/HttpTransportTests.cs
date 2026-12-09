using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using DataDico.Shared.Catalog;
using DataDico.Shared.Mcp;
using DataDico.Tests.Infrastructure;
using DataDico.Tests.Support;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;

namespace DataDico.Tests.Features.Mcp;

[Collection(EnvironmentCollection.Name)]
public class HttpTransportTests
{
    [Fact]
    public async Task Http_client_lists_and_calls_delivered_tools()
    {
        await using var app = await StartAppAsync(CatalogSeed.AddDefaultAsync);
        await using var client = await CreateClientAsync(app);

        var tools = await client.ListToolsAsync();
        Assert.Equal(
            McpToolNames.Delivered.OrderBy(name => name),
            tools.Select(tool => tool.Name).OrderBy(name => name));
        var result = await client.CallToolAsync(McpToolNames.ListDatasources);

        Assert.False(result.IsError);
        Assert.Equal(3, result.StructuredContent!.Value.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Startup_prints_mcp_url()
    {
        var port = FreePort();
        var dataDir = Directory.CreateTempSubdirectory("datadico-http-startup-").FullName;
        using var process = DataDicoProcess.Start(
            ["serve", "--port", port.ToString(), "--data-dir", dataDir]);
        var lines = new List<string>();
        var read = ReadLinesAsync(process.StandardOutput, lines);
        try
        {
            await WaitAsync(() => lines.Any(line =>
                line.Contains($"MCP HTTP : http://127.0.0.1:{port}/mcp",
                    StringComparison.Ordinal)));
        }
        finally
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            await read;
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataDir, true);
        }
    }

    [Fact]
    public async Task Get_mcp_with_html_accept_is_not_served_by_spa_fallback()
    {
        await using var app = await StartAppAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/mcp");
        request.Headers.Accept.ParseAdd("text/html");

        using var response = await app.App.GetTestClient().SendAsync(request);

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.NotEqual("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Responses_have_no_session_id_header()
    {
        await using var app = await StartAppAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = new StringContent(JsonSerializer.Serialize(new
            {
                jsonrpc = "2.0",
                id = 1,
                method = "initialize",
                @params = new
                {
                    protocolVersion = "2025-11-25",
                    capabilities = new { },
                    clientInfo = new { name = "datadico-tests", version = "1.0" },
                },
            }), Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));

        using var response = await app.App.GetTestClient().SendAsync(request);

        Assert.False(response.Headers.Contains("Mcp-Session-Id"));
    }

    [Fact]
    public async Task Disposing_http_client_keeps_service_running()
    {
        await using var app = await StartAppAsync(CatalogSeed.AddDefaultAsync);
        await using (var client = await CreateClientAsync(app))
        {
            Assert.NotEmpty(await client.ListToolsAsync());
        }

        Assert.Equal(HttpStatusCode.OK,
            (await app.App.GetTestClient().GetAsync("/api/health")).StatusCode);
        await using var next = await CreateClientAsync(app);
        Assert.NotEmpty(await next.ListToolsAsync());
    }

    [Fact]
    public async Task Client_abort_cancels_only_its_request()
    {
        var blocker = new BlockFirstReaderInterceptor();
        await using var app = await StartAppAsync(
            CatalogSeed.AddDefaultAsync,
            services => services.AddSingleton<IInterceptor>(blocker));
        await using var client = await CreateClientAsync(app);
        blocker.Arm();
        using var cancellation = new CancellationTokenSource();
        var call = client.CallToolAsync(
            McpToolNames.ListDatasources,
            cancellationToken: cancellation.Token).AsTask();
        await blocker.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancellation.Cancel();

        // RequestAborted -> CancellationToken de l'outil (spec US-28). Le SDK 2.4.1 n'envoie pas
        // notifications/cancelled en Streamable HTTP : l'abandon HTTP peut surgir en
        // HttpRequestException (499) au lieu d'OperationCanceledException selon la course
        // (modelcontextprotocol/csharp-sdk#1365).
        await blocker.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var error = await Record.ExceptionAsync(() => call);
        Assert.True(error is OperationCanceledException or HttpRequestException,
            $"Exception inattendue : {error?.GetType().FullName ?? "aucune"}");
        var next = await client.CallToolAsync(McpToolNames.ListDatasources);
        Assert.False(next.IsError);
    }

    internal static async Task<TestApp> StartAppAsync(
        Func<CatalogDbContext, Task>? seed = null,
        Action<IServiceCollection>? configure = null)
    {
        var dataDir = Directory.CreateTempSubdirectory("datadico-http-").FullName;
        await CatalogSeed.InitializeAsync(dataDir, seed);
        return await TestApp.StartAsync(dataDir, configure);
    }

    internal static async Task<McpClient> CreateClientAsync(TestApp app)
    {
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(app.Client.BaseAddress!, "mcp"),
                TransportMode = HttpTransportMode.StreamableHttp,
            },
            app.App.GetTestClient());
        return await McpClient.CreateAsync(transport);
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static async Task WaitAsync(Func<bool> condition)
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!condition())
        {
            cancellation.Token.ThrowIfCancellationRequested();
            await Task.Delay(20, cancellation.Token);
        }
    }

    private static async Task ReadLinesAsync(StreamReader reader, ICollection<string> lines)
    {
        while (await reader.ReadLineAsync() is { } line)
            lock (lines)
                lines.Add(line);
    }

    private sealed class BlockFirstReaderInterceptor : DbCommandInterceptor
    {
        private int _armed;
        private int _blocked;

        public TaskCompletionSource Started { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Cancelled { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Active le blocage ; les requetes du demarrage ne sont pas interceptees.</summary>
        public void Arm() => Volatile.Write(ref _armed, 1);

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (Volatile.Read(ref _armed) == 1 && Interlocked.Exchange(ref _blocked, 1) == 0)
            {
                Started.TrySetResult();
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    Cancelled.TrySetResult();
                    throw;
                }
            }
            return await base.ReaderExecutingAsync(
                command, eventData, result, cancellationToken);
        }
    }
}
