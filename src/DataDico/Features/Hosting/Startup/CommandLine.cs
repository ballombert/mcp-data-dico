using DataDico.Features.Mcp.StdioHost;

namespace DataDico.Features.Hosting.Startup;

public enum CommandKind { Serve, Version, Help, McpHelp, McpStdio }

public sealed record CommandLineOptions(CommandKind Command, string? DataDir, int Port);

public sealed class CommandLineException(string message) : Exception(message);

public static class CommandLine
{
    public const int DefaultPort = 5178;

    public const string Usage = """
        Usage :
          datadico [serve] [--data-dir <dir>] [--port <1024-65535>]
          datadico mcp stdio [--data-dir <dir>]
          datadico --version
          datadico --help
        """;

    public static CommandLineOptions Parse(IReadOnlyList<string> args)
    {
        if (args.Count > 0 && args[0] == "mcp")
        {
            var options = McpCommand.Parse(args);
            return new(options.Help ? CommandKind.McpHelp : CommandKind.McpStdio, options.DataDir, DefaultPort);
        }

        var command = CommandKind.Serve;
        string? dataDir = null;
        var port = DefaultPort;
        var commandSeen = false;

        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "--version" or "-v":
                    return new(CommandKind.Version, null, port);
                case "--help" or "-h":
                    return new(CommandKind.Help, null, port);
                case "--data-dir":
                    dataDir = Value(args, ref i, arg);
                    if (string.IsNullOrWhiteSpace(dataDir)) throw new CommandLineException("--data-dir : repertoire vide.");
                    break;
                case "--port":
                    var raw = Value(args, ref i, arg);
                    if (!int.TryParse(raw, out port) || port is < 1024 or > 65535)
                        throw new CommandLineException($"--port : valeur invalide '{raw}' (1024-65535).");
                    break;
                case "serve" when !commandSeen:
                    commandSeen = true;
                    break;
                default:
                    throw new CommandLineException(arg.StartsWith('-') ? $"Option inconnue : {arg}" : $"Commande inconnue : {arg}");
            }
        }
        return new(command, dataDir, port);
    }

    private static string Value(IReadOnlyList<string> args, ref int i, string option)
    {
        if (i + 1 >= args.Count || args[i + 1].StartsWith("--"))
            throw new CommandLineException($"{option} : valeur manquante.");
        return args[++i];
    }
}
