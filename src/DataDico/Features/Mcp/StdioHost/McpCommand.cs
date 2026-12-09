using DataDico.Features.Hosting.Startup;

namespace DataDico.Features.Mcp.StdioHost;

public sealed record StdioOptions(string? DataDir, bool Help = false);

public static class McpCommand
{
    public static StdioOptions Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 2 && args[1] is "--help" or "-h")
            return new StdioOptions(null, true);

        var dataDir = (string?)null;
        var help = false;

        if (args.Count < 2)
            throw new CommandLineException("La commande 'mcp' exige la sous-commande 'stdio'.");
        if (args[1] != "stdio")
            throw new CommandLineException($"Sous-commande MCP inconnue : {args[1]}");

        for (var i = 2; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--help" or "-h":
                    help = true;
                    break;
                case "--data-dir":
                    if (i + 1 >= args.Count || args[i + 1].StartsWith("--"))
                        throw new CommandLineException("--data-dir : valeur manquante.");
                    dataDir = args[++i];
                    if (string.IsNullOrWhiteSpace(dataDir))
                        throw new CommandLineException("--data-dir : repertoire vide.");
                    break;
                default:
                    throw new CommandLineException(args[i].StartsWith('-')
                        ? $"Option inconnue : {args[i]}"
                        : $"Argument inconnu : {args[i]}");
            }
        }

        return new StdioOptions(dataDir, help);
    }
}
