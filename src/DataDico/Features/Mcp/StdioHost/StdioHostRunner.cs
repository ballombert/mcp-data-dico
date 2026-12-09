using DataDico.Shared.Catalog;
using DataDico.Features.Hosting.Startup;
using Microsoft.Extensions.Hosting;
using System.Runtime.InteropServices;

namespace DataDico.Features.Mcp.StdioHost;

public static class StdioHostRunner
{
    public static async Task<int> RunAsync(StdioOptions options)
    {
        Console.SetOut(Console.Error);
        using var shutdown = new StartupShutdown();
        IHost? host = null;
        try
        {
            host = StdioHostBuilder.Build(options);
            await host.Services.GetRequiredService<CatalogDatabase>().MigrateAsync(
                host.Services, shutdown.Token);
            var logger = host.Services.GetRequiredService<ILoggerFactory>()
                .CreateLogger("DataDico.Mcp.Stdio");
            var database = host.Services.GetRequiredService<CatalogDatabase>();
            logger.LogInformation(
                "MCP stdio demarre (version {Version}, catalogue {CatalogPath}, outils {ToolCount})",
                HealthEndpoints.Version, database.FilePath, DataDico.Shared.Mcp.McpToolNames.Delivered.Count);
            await host.RunAsync(shutdown.Token);
            return Program.ExitOk;
        }
        catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
        {
            return Program.ExitOk;
        }
        catch (CatalogTooNewException ex)
        {
            await Console.Error.WriteLineAsync($"catalog-newer-than-binary : {ex.Message}");
            return Program.ExitCatalogTooNew;
        }
        catch (CatalogLockedException ex)
        {
            await Console.Error.WriteLineAsync($"catalog-locked : {ex.Message}");
            return Program.ExitCatalogLocked;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogUnhandled(host, ex);
            return Program.ExitError;
        }
        finally
        {
            if (host is not null)
                host.Dispose();
        }
    }

    private static void LogUnhandled(IHost? host, Exception ex)
    {
        if (host is not null)
        {
            host.Services.GetRequiredService<ILoggerFactory>()
                .CreateLogger("DataDico.Mcp.Stdio")
                .LogError("Erreur non geree du type {ExceptionType}.", ex.GetType().FullName);
            return;
        }

        Console.Error.WriteLine($"Erreur non geree du type {ex.GetType().FullName}.");
    }

    private sealed class StartupShutdown : IDisposable
    {
        private readonly CancellationTokenSource _cancellation = new();
        private readonly PosixSignalRegistration? _sigterm;

        public StartupShutdown()
        {
            Console.CancelKeyPress += OnCancelKeyPress;
            if (!OperatingSystem.IsWindows())
            {
                _sigterm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, OnSignal);
            }
        }

        public CancellationToken Token => _cancellation.Token;

        public bool IsCancellationRequested => _cancellation.IsCancellationRequested;

        public void Dispose()
        {
            Console.CancelKeyPress -= OnCancelKeyPress;
            _sigterm?.Dispose();
            _cancellation.Dispose();
        }

        private void OnCancelKeyPress(object? sender, ConsoleCancelEventArgs e)
        {
            e.Cancel = true;
            Cancel();
        }

        private void OnSignal(PosixSignalContext context)
        {
            context.Cancel = true;
            Cancel();
        }

        private void Cancel()
        {
            if (!_cancellation.IsCancellationRequested)
                _cancellation.Cancel();
        }
    }
}
