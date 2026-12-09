# MCP / HttpTransport - US-28

Expose le serveur MCP commun via Streamable HTTP, en mode sans etat, dans le service `datadico serve`.

- Story : [US-28 - Utiliser MCP HTTP avec les memes resultats](../../../../../docs/slices/R3/US-28-mcp-http/us.md)
- Spec technique : [spec-technique.md](../../../../../docs/slices/R3/US-28-mcp-http/spec-technique.md)

## Fichiers principaux

- `McpHttpEndpoints.cs` : enregistrement du transport HTTP et endpoint MCP.
- `../StdioHost/` : hote stdio partageant le meme `AddDataDicoMcpServer()`.
- `Shared/Security/LocalRequestGuard.cs` : protection locale specifique `/mcp`.

## Endpoint

- `POST http://127.0.0.1:<port>/mcp`
- Transport Streamable HTTP sans session (`Mcp-Session-Id` absent).
- Le endpoint utilise les memes outils, schemas et resultats que le transport stdio.
