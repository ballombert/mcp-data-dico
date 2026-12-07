using DataDico.Features.Hosting.Startup;
using DataDico.Shared.Catalog;

namespace DataDico;

public static class Program
{
    public const int ExitOk = 0;
    public const int ExitError = 1;
    public const int ExitUsage = 2;
    public const int ExitCatalogTooNew = 3;

    public static async Task<int> Main(string[] args)
    {
        CommandLineOptions options;
        try
        {
            options = CommandLine.Parse(args);
        }
        catch (CommandLineException ex)
        {
            await Console.Error.WriteLineAsync(ex.Message);
            await Console.Error.WriteLineAsync(CommandLine.Usage);
            return ExitUsage;
        }

        switch (options.Command)
        {
            case CommandKind.Version:
                Console.WriteLine($"datadico {HealthEndpoints.Version}");
                return ExitOk;
            case CommandKind.Help:
                Console.WriteLine(CommandLine.Usage);
                return ExitOk;
        }

        var paths = DataDirectory.Ensure(DataDirectory.Resolve(options.DataDir));
        var app = AppHost.Build(AppHost.CreateBuilder(paths, options.Port));
        try
        {
            await AppHost.InitializeAsync(app);
        }
        catch (CatalogTooNewException ex)
        {
            await Console.Error.WriteLineAsync($"catalog-newer-than-binary : {ex.Message}");
            return ExitCatalogTooNew;
        }
        catch (IOException)
        {
            await Console.Error.WriteLineAsync("catalog-locked : le catalogue est verrouille par un autre processus.");
            return ExitError;
        }

        try
        {
            await app.StartAsync();
        }
        catch (IOException ex) when (ex.Message.Contains("address already in use", StringComparison.OrdinalIgnoreCase)
                                     || ex.InnerException is System.Net.Sockets.SocketException)
        {
            await Console.Error.WriteLineAsync($"Le port {options.Port} est deja utilise. Choisissez un autre port avec --port.");
            return ExitError;
        }
        Console.WriteLine($"DataDico {HealthEndpoints.Version} disponible sur http://localhost:{options.Port}/ (donnees : {paths.DataDir})");
        await app.WaitForShutdownAsync();
        return ExitOk;
    }
}
