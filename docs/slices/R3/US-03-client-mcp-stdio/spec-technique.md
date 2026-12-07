# Spec technique - US-03 - Brancher un client MCP stdio

| Champ | Valeur |
|---|---|
| Story | [US-03](./us.md) |
| Increment | R3 |
| Statut | Prete |
| ADR | 0002, 0003, 0004, 0007 |
| Architecture commune | [ARCHITECTURE-R3](../ARCHITECTURE-R3.md) (et [ARCHITECTURE-R1](../../R1/ARCHITECTURE-R1.md)) |
| Slice code | `src/DataDico/Features/Mcp/StdioHost` |

## Fichiers

- `Features/Mcp/StdioHost/McpCommand.cs` : analyse de `mcp stdio [--data-dir <dir>]` (branchee dans `Features/Hosting/Startup/CommandLine.cs`).
- `Features/Mcp/StdioHost/StdioHostBuilder.cs` : `static IHost Build(StdioOptions options)` ; construit un `Host.CreateApplicationBuilder` (Generic Host, pas de `WebApplication`).
- `Features/Mcp/StdioHost/StdioHostRunner.cs` : sequence de demarrage/arret, codes de sortie.
- `Features/Mcp/StdioHost/README.md`.
- `Shared/Mcp/McpServerSetup.cs`, `McpToolNames.cs`, `McpToolRunner.cs`, `McpToolException.cs`, `McpErrorCode.cs`, `McpJson.cs`, `McpLimitsOptions.cs` (socle commun, voir architecture ; cree par cette story car c'est la premiere a heberger un serveur MCP).
- `Features/Hosting/Startup/CommandLine.cs` (modifie) : nouvelle commande `mcp`.
- `Program.cs` (modifie) : dispatch `serve` / `mcp stdio`.
- `DataDico.csproj` : references `ModelContextProtocol`, `ModelContextProtocol.AspNetCore`.
- `docs/guides/clients-mcp.md` (nouveau, guide utilisateur) : section stdio (exemples ci-dessous, chemins par OS, depannage : journaux sur stderr, code de sortie).
- Tests : `tests/DataDico.Tests/Features/Mcp/StdioHostTests.cs`, `tests/DataDico.Tests/Process/StdioProcessTests.cs`, `tests/DataDico.Tests/Support/McpInMemory.cs`, `Support/DataDicoProcess.cs`.

## Contrats

### Ligne de commande

```text
datadico mcp stdio [--data-dir <dir>]
```

- Resolution du repertoire identique a `serve` (ADR-0002) : `--data-dir` > `DATADICO_DATA_DIR` > dossier utilisateur de l'OS.
- `datadico mcp` sans sous-commande, sous-commande inconnue, ou option non supportee (`--port` compris) : usage sur stderr, code 2. Rien n'est ecrit sur stdout.
- `--help` en mode `mcp` : aide sur stderr, code 0.

### Protocole

- Transport stdio du SDK (`WithStdioServerTransport`) : messages JSON-RPC delimites par des fins de ligne sur stdin/stdout.
- `initialize` -> `serverInfo = { name: "datadico", version: <AppVersion> }`, `capabilities.tools` annonce, `instructions` (texte de l'architecture). Version de protocole negociee par le SDK.
- `tools/list` -> exactement `McpToolNames.Delivered` (a la fin de R3 : `list_datasources`, `search_tables`, `get_tables_context`), chacun avec `inputSchema`, `outputSchema`, `annotations` (`readOnlyHint: true`, `destructiveHint: false`, `idempotentHint: true`, `openWorldHint: false`).
- Aucune ressource, aucun prompt, pas de journalisation MCP (`logging`) en R3.

## Regles / Algorithme

Demarrage (`StdioHostRunner.RunAsync`) :

1. Premiere instruction du mode stdio : `Console.SetOut(Console.Error)` (toute ecriture accidentelle `Console.Write*` part sur stderr ; le transport SDK ecrit sur le flux brut `Console.OpenStandardOutput()`).
2. Resoudre et creer le repertoire de donnees (meme code que `serve` : `DataDirectory`).
3. `CatalogMigrator.MigrateAsync` sous verrou (`catalog.migrate.lock`, voir US-37) **avant** de demarrer le transport : aucun message MCP n'est lu tant que le catalogue n'est pas pret. Echecs : `catalog-newer-than-binary` -> message stderr, code 3 ; `catalog-locked` -> message stderr, code 4 ; autre -> code 1.
4. Construire l'hote :
   - `builder.Logging.ClearProviders(); builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);` (aucun autre fournisseur) ; niveaux par defaut `Information`, `Microsoft.EntityFrameworkCore` = `Warning`, configurables par `appsettings.json` / variables `Logging__LogLevel__*`.
   - `services.AddCatalog(dataDir)` (Shared/Catalog, R1), options `DataDico:Limits:Mcp` (`ValidateOnStart`).
   - `services.AddDataDicoMcpServer().WithStdioServerTransport();`
   - `HostOptions.ShutdownTimeout = 5 s`.
   - Aucun `IServer`, aucun endpoint, aucun fichier statique, aucune dependance a `wwwroot` : Vue n'est pas chargee.
5. Journal stderr `Information` : `MCP stdio demarre (version, catalogue <chemin>, outils <n>)`.
6. `await host.RunAsync()`.

Arret :

- Fermeture de stdin par le client : le transport SDK termine la session unique et arrete l'application ; les appels en cours recoivent l'annulation ; les connexions SQLite sont liberees ; code 0 en moins de 5 s.
- SIGTERM / Ctrl+C : arret identique, code 0.
- Exception non geree dans l'hote : journal stderr (type, sans message de pilote), code 1.

## Limites chiffrees

| Limite | Valeur |
|---|---|
| Delai d'arret apres fermeture de stdin | <= 5 s (`ShutdownTimeout`) |
| Attente du verrou de migration | 30 s (`DataDico:Catalog:MigrationLockTimeoutSeconds`, voir US-37) |
| Octets ecrits sur stdout hors JSON-RPC | 0 |

## Configuration client

VS Code (`.vscode/mcp.json` du projet ou configuration utilisateur) :

```json
{
  "servers": {
    "datadico": {
      "type": "stdio",
      "command": "/opt/datadico/datadico",
      "args": ["mcp", "stdio", "--data-dir", "/Users/moi/Library/Application Support/DataDico"]
    }
  }
}
```

Variante Windows : `"command": "C:\\Outils\\DataDico\\datadico.exe"`, `"args": ["mcp", "stdio", "--data-dir", "C:\\Users\\moi\\AppData\\Local\\DataDico"]`. Variante par environnement : `"env": { "DATADICO_DATA_DIR": "/srv/datadico" }` sans `--data-dir`. Le meme `--data-dir` que le service `serve` permet de partager le catalogue (US-37). Aucun secret n'est necessaire : les outils lisent uniquement le catalogue.

## Tests

| Critere | Test |
|---|---|
| CA1 negociation et decouverte sans Vue | `StdioProcessTests.Client_negotiates_and_lists_delivered_tools` : `StdioClientTransport { Command = "dotnet", Arguments = [DataDico.dll, "mcp", "stdio", "--data-dir", <tmp>] }` puis `McpClient.CreateAsync` ; verifie `ServerInfo.Name == "datadico"`, `ListToolsAsync()` = `McpToolNames.Delivered` (noms et ordre ignore), annotations `ReadOnly`. `StdioHostTests.Stdio_host_registers_no_http_server_nor_ui` : `StdioHostBuilder.Build(...)` -> `IServer` et `IWebHostEnvironment` absents du conteneur, aucun `EndpointDataSource`. `StdioProcessTests.Stdio_mode_starts_without_wwwroot` : copie de la sortie de build sans `wwwroot` -> negociation reussie. |
| CA2 stdout exclusivement MCP et arret propre | `StdioProcessTests.Stdout_contains_only_jsonrpc_while_logs_go_to_stderr` : processus lance a la main (`Process`), `Logging__LogLevel__Default=Trace` ; envoi `initialize`, `notifications/initialized`, `tools/list`, un `tools/call` sur un outil inconnu (`does_not_exist`, erreur JSON-RPC) ; chaque ligne de stdout se deserialise en message JSON-RPC 2.0 (`jsonrpc == "2.0"`) ; stderr contient au moins une ligne de journal. `StdioProcessTests.Closing_stdin_exits_with_code_0_within_5s`. `StdioProcessTests.Sigterm_exits_cleanly` (Unix uniquement, `[SkippableFact]`). |
| Ligne de commande | `CommandLineTests.Mcp_without_subcommand_exits_2_with_nothing_on_stdout` ; `Mcp_stdio_rejects_port_option` ; `Mcp_stdio_uses_DATADICO_DATA_DIR`. |
| Catalogue | `StdioProcessTests.Newer_catalog_exits_3_without_writing_stdout` (migration inconnue inseree dans `__EFMigrationsHistory`). Verrou : voir US-37. |
| Socle in-memory | `McpServerSetupTests.In_memory_client_lists_same_tools_as_stdio` : `McpInMemory` (pipes + `StreamClientTransport`) renvoie la meme liste et les memes schemas d'entree que le processus reel. |

## Hors perimetre

Outils eux-memes (US-25 a US-27), transport HTTP (US-28), concurrence multi-processus (US-37), ressources/prompts MCP, notification `tools/list_changed`, authentification.

## Questions ouvertes

- Faut-il exposer une option `--log-level` en ligne de commande ? Non prevu : la configuration standard (`Logging__LogLevel__Default`) suffit.
