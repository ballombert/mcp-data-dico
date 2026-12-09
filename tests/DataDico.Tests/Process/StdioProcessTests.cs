using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using DataDico.Shared.Mcp;
using DataDico.Tests.Support;
using Microsoft.Data.Sqlite;
using ModelContextProtocol.Client;

namespace DataDico.Tests.Process;

[Trait("Category", "Process")]
public class StdioProcessTests
{
    [Fact]
    public async Task Client_negotiates_and_lists_delivered_tools()
    {
        var dataDir = Directory.CreateTempSubdirectory("datadico-stdio-client-").FullName;
        try
        {
            var transport = new StdioClientTransport(new StdioClientTransportOptions
            {
                Command = "dotnet",
                Arguments = [DataDicoProcess.DllPath, "mcp", "stdio", "--data-dir", dataDir],
            });
            await using var client = await McpClient.CreateAsync(transport);
            Assert.Equal("datadico", client.ServerInfo?.Name);

            var tools = await client.ListToolsAsync();
            Assert.Equal(
                McpToolNames.Delivered.OrderBy(name => name),
                tools.Select(tool => tool.Name).OrderBy(name => name));
            Assert.All(tools, tool =>
            {
                Assert.True(tool.ProtocolTool.Annotations?.ReadOnlyHint);
                Assert.Equal(JsonValueKind.Object, tool.ProtocolTool.InputSchema.ValueKind);
                Assert.NotNull(tool.ProtocolTool.OutputSchema);
            });
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataDir, true);
        }
    }

    [Fact]
    public async Task Authenticated_cursors_work_across_distinct_processes()
    {
        var dataDir = Directory.CreateTempSubdirectory("datadico-stdio-cursors-").FullName;
        try
        {
            await CatalogSeed.InitializeAsync(dataDir, CatalogSeed.AddSearchAsync);
            await using var firstClient = await McpClient.CreateAsync(new StdioClientTransport(
                new StdioClientTransportOptions
                {
                    Command = "dotnet",
                    Arguments = [DataDicoProcess.DllPath, "mcp", "stdio", "--data-dir", dataDir],
                }));
            await using var secondClient = await McpClient.CreateAsync(new StdioClientTransport(
                new StdioClientTransportOptions
                {
                    Command = "dotnet",
                    Arguments = [DataDicoProcess.DllPath, "mcp", "stdio", "--data-dir", dataDir],
                }));

            var listArguments = new Dictionary<string, object?> { ["limit"] = 1 };
            var listPages = await Task.WhenAll(
                firstClient.CallToolAsync(McpToolNames.ListDatasources, listArguments).AsTask(),
                secondClient.CallToolAsync(McpToolNames.ListDatasources, listArguments).AsTask());
            Assert.All(listPages, result => Assert.False(result.IsError));
            var listCursors = listPages
                .Select(result => result.StructuredContent!.Value
                    .GetProperty("nextCursor").GetString())
                .ToList();
            Assert.NotNull(listCursors[0]);
            Assert.Equal(listCursors[0], listCursors[1]);

            listArguments["cursor"] = listCursors[0];
            var listContinuation = await secondClient.CallToolAsync(
                McpToolNames.ListDatasources,
                listArguments);
            Assert.False(listContinuation.IsError);

            var searchArguments = new Dictionary<string, object?>
            {
                ["query"] = "lot",
                ["limit"] = 10,
            };
            var searchPages = await Task.WhenAll(
                firstClient.CallToolAsync(McpToolNames.SearchTables, searchArguments).AsTask(),
                secondClient.CallToolAsync(McpToolNames.SearchTables, searchArguments).AsTask());
            Assert.All(searchPages, result => Assert.False(result.IsError));
            var searchCursors = searchPages
                .Select(result => result.StructuredContent!.Value
                    .GetProperty("nextCursor").GetString())
                .ToList();
            Assert.NotNull(searchCursors[0]);
            Assert.Equal(searchCursors[0], searchCursors[1]);

            searchArguments["cursor"] = searchCursors[0];
            var searchContinuation = await secondClient.CallToolAsync(
                McpToolNames.SearchTables,
                searchArguments);
            Assert.False(searchContinuation.IsError);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataDir, true);
        }
    }

    [Fact]
    public async Task Stdio_mode_starts_without_wwwroot()
    {
        var output = Directory.CreateTempSubdirectory("datadico-no-wwwroot-").FullName;
        var dataDir = Directory.CreateTempSubdirectory("datadico-no-wwwroot-data-").FullName;
        try
        {
            CopyWithoutWwwroot(AppContext.BaseDirectory, output);
            var dllPath = Path.Combine(output, "datadico.dll");
            var transport = new StdioClientTransport(new StdioClientTransportOptions
            {
                Command = "dotnet",
                Arguments = [dllPath, "mcp", "stdio", "--data-dir", dataDir],
            });
            await using var client = await McpClient.CreateAsync(transport);
            Assert.Equal("datadico", client.ServerInfo?.Name);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(output, true);
            Directory.Delete(dataDir, true);
        }
    }

    [Fact]
    public async Task Stdout_contains_only_jsonrpc_while_logs_go_to_stderr()
    {
        var dataDir = Directory.CreateTempSubdirectory("datadico-stdio-protocol-").FullName;
        try
        {
            using var process = DataDicoProcess.Start(
                ["mcp", "stdio", "--data-dir", dataDir],
                new Dictionary<string, string?> { ["Logging__LogLevel__Default"] = "Trace" });
            var stdout = new List<string>();
            var stdoutTask = ReadLinesAsync(process.StandardOutput, stdout);
            var stderrTask = process.StandardError.ReadToEndAsync();

            await SendAsync(process, new
            {
                jsonrpc = "2.0",
                id = 1,
                method = "initialize",
                @params = new
                {
                    protocolVersion = "2025-06-18",
                    capabilities = new { },
                    clientInfo = new { name = "datadico-tests", version = "1.0" },
                },
            });
            await SendAsync(process, new { jsonrpc = "2.0", method = "notifications/initialized" });
            await SendAsync(process, new { jsonrpc = "2.0", id = 2, method = "tools/list", @params = new { } });
            await SendAsync(process, new
            {
                jsonrpc = "2.0",
                id = 3,
                method = "tools/call",
                @params = new { name = "does_not_exist", arguments = new { } },
            });

            await WaitForResponsesAsync(stdout, 3);
            process.StandardInput.Close();
            await process.WaitForExitAsync(new CancellationTokenSource(TimeSpan.FromSeconds(5)).Token);
            await stdoutTask;
            var stderr = await stderrTask;

            Assert.Equal(0, process.ExitCode);
            Assert.NotEmpty(stdout);
            Assert.All(stdout, line =>
            {
                using var document = JsonDocument.Parse(line);
                Assert.Equal("2.0", document.RootElement.GetProperty("jsonrpc").GetString());
            });
            Assert.Contains("MCP stdio", stderr);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataDir, true);
        }
    }

    [Fact]
    public async Task Initialize_advertises_only_tools_and_rejects_logging_set_level()
    {
        var dataDir = Directory.CreateTempSubdirectory("datadico-stdio-initialize-").FullName;
        try
        {
            using var process = DataDicoProcess.Start(["mcp", "stdio", "--data-dir", dataDir]);
            var stdout = new List<string>();
            var stdoutTask = ReadLinesAsync(process.StandardOutput, stdout);
            var stderrTask = process.StandardError.ReadToEndAsync();

            await SendAsync(process, new
            {
                jsonrpc = "2.0",
                id = 1,
                method = "initialize",
                @params = new
                {
                    protocolVersion = "2025-06-18",
                    capabilities = new { },
                    clientInfo = new { name = "datadico-tests", version = "1.0" },
                },
            });
            await WaitForResponsesAsync(stdout, 1);
            await SendAsync(process, new { jsonrpc = "2.0", method = "notifications/initialized" });
            await SendAsync(process, new
            {
                jsonrpc = "2.0",
                id = 2,
                method = "logging/setLevel",
                @params = new { level = "debug" },
            });
            await WaitForResponsesAsync(stdout, 2);

            process.StandardInput.Close();
            await process.WaitForExitAsync(new CancellationTokenSource(TimeSpan.FromSeconds(5)).Token);
            await stdoutTask;
            await stderrTask;

            Assert.Equal(0, process.ExitCode);
            using var initialize = JsonDocument.Parse(stdout[0]);
            var capabilities = initialize.RootElement
                .GetProperty("result")
                .GetProperty("capabilities");
            Assert.True(capabilities.TryGetProperty("tools", out _));
            Assert.False(capabilities.TryGetProperty("logging", out _));
            using var unsupported = JsonDocument.Parse(stdout[1]);
            Assert.Equal(-32601, unsupported.RootElement.GetProperty("error").GetProperty("code").GetInt32());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataDir, true);
        }
    }

    [Fact]
    public async Task Closing_stdin_exits_with_code_0_within_5s()
    {
        var dataDir = Directory.CreateTempSubdirectory("datadico-stdio-close-").FullName;
        try
        {
            using var process = DataDicoProcess.Start(["mcp", "stdio", "--data-dir", dataDir]);
            var stderr = process.StandardError.ReadToEndAsync();
            process.StandardInput.Close();
            await process.WaitForExitAsync(new CancellationTokenSource(TimeSpan.FromSeconds(5)).Token);
            await stderr;
            Assert.Equal(0, process.ExitCode);
            Assert.Equal(string.Empty, await process.StandardOutput.ReadToEndAsync());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataDir, true);
        }
    }

    [Fact]
    public async Task Sigterm_exits_cleanly()
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS())
            return;
        var dataDir = Directory.CreateTempSubdirectory("datadico-stdio-term-").FullName;
        try
        {
            using var process = DataDicoProcess.Start(["mcp", "stdio", "--data-dir", dataDir]);
            process.StandardInput.AutoFlush = true;
            var stderr = new List<string>();
            var stderrTask = ReadLinesAsync(process.StandardError, stderr);
            await WaitForLogAsync(stderr, "MCP stdio demarre");
            Assert.Equal(0, Kill(process.Id, 15));
            await process.WaitForExitAsync(new CancellationTokenSource(TimeSpan.FromSeconds(5)).Token);
            await stderrTask;
            Assert.Equal(0, process.ExitCode);
            Assert.Equal(string.Empty, await process.StandardOutput.ReadToEndAsync());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataDir, true);
        }
    }

    [Theory]
    [InlineData(15)]
    [InlineData(2)]
    public async Task Signal_during_catalog_migration_exits_cleanly(int signal)
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS())
            return;
        var dataDir = Directory.CreateTempSubdirectory("datadico-stdio-signal-migration-").FullName;
        try
        {
            var lockPath = Path.Combine(dataDir, "catalog.migrate.lock");
            await using var lockHandle = new FileStream(
                lockPath,
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None,
                1,
                FileOptions.DeleteOnClose);
            using var process = DataDicoProcess.Start(["mcp", "stdio", "--data-dir", dataDir]);
            var stderr = process.StandardError.ReadToEndAsync();
            await Task.Delay(250);

            var elapsed = Stopwatch.StartNew();
            Assert.Equal(0, Kill(process.Id, signal));
            await process.WaitForExitAsync(new CancellationTokenSource(TimeSpan.FromSeconds(5)).Token);
            elapsed.Stop();
            await stderr;

            Assert.Equal(0, process.ExitCode);
            Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(5));
            Assert.Equal(string.Empty, await process.StandardOutput.ReadToEndAsync());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataDir, true);
        }
    }

    [Fact]
    public async Task Newer_catalog_exits_3_without_writing_stdout()
    {
        var dataDir = Directory.CreateTempSubdirectory("datadico-newer-stdio-").FullName;
        try
        {
            var first = await DataDicoProcess.RunAsync(
                ["mcp", "stdio", "--data-dir", dataDir],
                closeStandardInput: true);
            Assert.Equal(0, first.ExitCode);
            await using (var connection = new SqliteConnection(
                $"Data Source={Path.Combine(dataDir, "catalog.db")};Pooling=false"))
            {
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText =
                    "INSERT INTO __EFMigrationsHistory VALUES ('29991231000000_Future', '99.0.0')";
                await command.ExecuteNonQueryAsync();
            }

            var result = await DataDicoProcess.RunAsync(
                ["mcp", "stdio", "--data-dir", dataDir],
                closeStandardInput: true);
            Assert.Equal(3, result.ExitCode);
            Assert.Equal(string.Empty, result.StandardOutput);
            Assert.Contains("catalog-newer-than-binary", result.StandardError);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(dataDir, true);
        }
    }

    private static async Task SendAsync(System.Diagnostics.Process process, object message) =>
        await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(message));

    private static async Task WaitForResponsesAsync(IReadOnlyCollection<string> lines, int count)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (lines.Count < count && DateTime.UtcNow < deadline)
            await Task.Delay(10);
        Assert.True(lines.Count >= count, $"Seulement {lines.Count} reponses JSON-RPC recues.");
    }

    private static async Task WaitForLogAsync(IReadOnlyCollection<string> lines, string text)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (!lines.Any(line => line.Contains(text, StringComparison.Ordinal)) && DateTime.UtcNow < deadline)
            await Task.Delay(10);
        Assert.True(lines.Any(line => line.Contains(text, StringComparison.Ordinal)),
            $"Journal attendu non recu : {text}");
    }

    private static async Task ReadLinesAsync(StreamReader reader, ICollection<string> lines)
    {
        while (await reader.ReadLineAsync() is { } line)
            lock (lines)
                lines.Add(line);
    }

    private static void CopyWithoutWwwroot(string source, string destination)
    {
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, file);
            if (relative.Split(Path.DirectorySeparatorChar).Contains("wwwroot"))
                continue;
            var target = Path.Combine(destination, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, true);
        }
    }

    [DllImport("libc", SetLastError = true)]
    private static extern int kill(int pid, int sig);

    private static int Kill(int pid, int signal) => kill(pid, signal);
}
