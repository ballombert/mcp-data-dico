# MCP / StdioHost - US-03

Hote MCP stdio sans Kestrel ni interface Vue. Il initialise le catalogue, annonce les outils livres et reserve stdout au protocole JSON-RPC.

- Story : [US-03 - Brancher un client MCP stdio](../../../../../docs/slices/R3/US-03-client-mcp-stdio/us.md)
- Spec technique : [spec-technique.md](../../../../../docs/slices/R3/US-03-client-mcp-stdio/spec-technique.md)

## Fichiers principaux

- `McpCommand.cs` : arguments `mcp stdio`.
- `StdioHostBuilder.cs` : Generic Host MCP sans serveur HTTP.
- `StdioHostRunner.cs` : migration, demarrage et codes de sortie.
- `Shared/Mcp/McpServerSetup.cs` : enregistrement commun du serveur MCP.

## Endpoint / transport

- Transport stdio lance par `datadico mcp stdio [--data-dir <dir>]`.
- Aucun endpoint HTTP n'est expose par cette slice.
