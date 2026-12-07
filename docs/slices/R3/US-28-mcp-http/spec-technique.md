# Spec technique - US-28 - Utiliser MCP HTTP avec les memes resultats

| Champ | Valeur |
|---|---|
| Story | [US-28](./us.md) |
| Increment | R3 |
| Statut | Prete |
| ADR | 0002, 0007, 0009, 0016 (Proposee) |
| Architecture commune | [ARCHITECTURE-R3](../ARCHITECTURE-R3.md) |
| Slice code | `src/DataDico/Features/Mcp/HttpTransport` |

Prerequis : acceptation de l'[ADR-0016](../../../adr/0016-protection-endpoint-mcp-http.md) (regle de garde locale propre a `/mcp`). Sans elle, l'ADR-0009 imposerait `X-DataDico-Request` que les clients MCP n'envoient pas.

## Fichiers

- `Features/Mcp/HttpTransport/McpHttpEndpoints.cs` : `IServiceCollection AddDataDicoMcpHttp(this IServiceCollection)` (`AddDataDicoMcpServer().WithHttpTransport(...)`) et `IEndpointRouteBuilder MapDataDicoMcp(this IEndpointRouteBuilder)` (`MapMcp("/mcp")`).
- `Features/Mcp/HttpTransport/README.md`.
- `Features/Hosting/Startup/AppHost.cs` (modifie) : appelle `AddDataDicoMcpHttp()` et `MapDataDicoMcp()` ; affiche au demarrage `MCP HTTP : http://127.0.0.1:<port>/mcp`.
- `Features/Hosting/EmbeddedUi/EmbeddedUiEndpoints.cs` (modifie) : le repli SPA exclut le prefixe `/mcp` (comme `/api`).
- `Shared/Security/LocalRequestGuard.cs` (modifie) : regle `/mcp` de l'ADR-0016.
- `docs/guides/clients-mcp.md` (complete) : section HTTP, port personnalise, prerequis `serve` actif.
- Tests : `tests/DataDico.Tests/Features/Mcp/HttpTransportTests.cs`, `tests/DataDico.Tests/Features/Mcp/McpTransportParityTests.cs`, `tests/DataDico.Tests/Process/McpProcessParityTests.cs`, `tests/DataDico.Tests/Shared/LocalRequestGuardTests.cs` (complete).

## Contrats

- Endpoint : `http://127.0.0.1:<port>/mcp` (port `serve`, defaut 5178 ; aussi `http://localhost:5178/mcp`, `http://[::1]:5178/mcp`). Transport Streamable HTTP du SDK, mode **sans etat** : chaque `POST /mcp` porte un message JSON-RPC ; reponse JSON ou flux SSE limite a la requete, pas d'en-tete `Mcp-Session-Id`, pas de `GET` de flux autonome, SSE herite desactive (`EnableLegacySse = false`).
- Outils, schemas, resultats et codes d'erreur : identiques a stdio (meme `AddDataDicoMcpServer()`), voir US-25, US-26, US-27 et l'architecture R3.
- Reponses de la garde (avant le SDK, `application/problem+json` comme l'API) :

| Cas | Statut | `code` |
|---|---|---|
| Adresse distante non loopback | 403 | `remote-address-forbidden` |
| `Host` non local | 400 | `invalid-host` |
| `Origin` present et etranger, ou `null` | 403 | `origin-forbidden` |
| `POST` sans `Content-Type: application/json` | 415 | `unsupported-media-type` |

Si R1 a deja nomme differemment les codes `remote-address-forbidden`, `invalid-host` ou `origin-forbidden`, les noms R1 sont conserves. Les erreurs de protocole (`Accept` incorrect, JSON-RPC invalide) sont renvoyees par le SDK.

## Regles / Algorithme

1. `AddDataDicoMcpHttp` :
   ```csharp
   services.AddDataDicoMcpServer()
       .WithHttpTransport(o =>
       {
           o.SessionMode = HttpServerSessionMode.Stateless;
           o.EnableLegacySse = false;
       });
   ```
2. Pipeline `serve` : `CorrelationMiddleware` -> `LocalRequestGuard` -> routage ; `app.MapDataDicoMcp()` apres les endpoints `/api`. `ListenLocalhost(port)` inchange (ADR-0009).
3. `LocalRequestGuard` : si `Path.StartsWithSegments("/mcp")`, appliquer la regle ADR-0016 (loopback, Host, Origin local ou absent, `Content-Type` JSON pour POST, pas d'exigence `X-DataDico-Request`) ; sinon regle ADR-0009 inchangee.
4. Cycle de vie : sans etat, aucune ressource n'est liee au client ; la deconnexion d'un client annule seulement sa requete en cours (`RequestAborted` -> `CancellationToken` de l'outil). Le service s'arrete uniquement par signal de l'hote.
5. Parite : aucune branche de code dependante du transport dans les outils, handlers ou `McpToolRunner` ; `correlationId` est genere par appel dans les deux transports (seule difference admise, exclue des comparaisons). Les curseurs sont deterministes.

## Limites chiffrees

Memes limites d'outil que stdio (architecture R3). Corps de requete `POST /mcp` : limite Kestrel par defaut (30 Mo) jugee suffisante, les arguments des outils etant bornes (10 noms x 300 caracteres, `query` 200 caracteres).

## Configuration client

Prerequis : `datadico serve --data-dir <dir>` actif (service ou terminal).

VS Code (`.vscode/mcp.json`) :

```json
{
  "servers": {
    "datadico-http": {
      "type": "http",
      "url": "http://127.0.0.1:5178/mcp"
    }
  }
}
```

Port personnalise : `datadico serve --port 5200` -> `"url": "http://127.0.0.1:5200/mcp"`. Aucun en-tete ni jeton n'est requis. Utiliser `127.0.0.1` ou `localhost`, jamais le nom de la machine ni une adresse reseau (refuses).

## Tests

Catalogue commun aux tests de parite : celui de US-27 + 120 objets `dd_bulk` de US-26.

| Critere | Test |
|---|---|
| CA1 decouverte et appel par HTTP | `HttpTransportTests.Http_client_lists_and_calls_delivered_tools` (`DataDicoFactory`, `HttpClientTransport(new() { Endpoint = <base>/mcp, TransportMode = StreamableHttp }, factory.CreateClient())`, `ListToolsAsync` = `McpToolNames.Delivered`, appel `list_datasources` reussi). `HttpTransportTests.Startup_prints_mcp_url`. `HttpTransportTests.Get_mcp_with_html_accept_is_not_served_by_spa_fallback`. `HttpTransportTests.Responses_have_no_session_id_header`. |
| CA2 resultats et erreurs equivalents HTTP / stdio | `McpTransportParityTests.Same_results_and_errors_over_http_and_stream` : scenario fixe execute via HTTP en processus et via `McpInMemory` sur le meme repertoire : `tools/list` (noms, descriptions, `inputSchema`, `outputSchema`, annotations egaux), `list_datasources`, `search_tables` 3 pages (curseurs egaux), `get_tables_context` avec objets valides, `unavailable`, `notReturned`, et erreurs `invalid-argument`, `invalid-cursor`, `datasource-not-found`, `request-too-large` ; JSON normalise (sans `correlationId`) strictement egal, `isError` egal. `McpProcessParityTests.Real_stdio_and_real_http_processes_return_equivalent_results` : meme scenario reduit avec `datadico serve --port <libre>` et `datadico mcp stdio` lances comme processus sur le meme `--data-dir` (`StdioClientTransport` et `HttpClientTransport`). |
| CA2 fermer le client HTTP n'arrete pas le service | `HttpTransportTests.Disposing_http_client_keeps_service_running` (dispose du `McpClient`, puis `GET /api/health` 200 et nouveau client MCP fonctionnel). `McpProcessParityTests.Closing_http_client_keeps_serve_process_alive` (processus `serve` toujours actif, `HasExited == false`, health 200). `HttpTransportTests.Client_abort_cancels_only_its_request` (annulation d'un appel en cours ; appel suivant reussi). |
| Garde locale `/mcp` (ADR-0016) | `LocalRequestGuardTests.Mcp_post_without_origin_and_without_csrf_header_is_allowed` ; `Mcp_post_with_foreign_origin_is_403` (`https://evil.example`) ; `Mcp_post_with_null_origin_is_403` ; `Mcp_post_with_same_origin_is_allowed` (`http://127.0.0.1:<port>`) ; `Mcp_with_foreign_host_is_400` (`Host: evil.example`) ; `Mcp_from_remote_ip_is_403` ; `Mcp_post_text_plain_is_415` ; `Api_post_still_requires_csrf_header` (non-regression ADR-0009). |

## Hors perimetre

Mode avec sessions (notifications non sollicitees, reprise), SSE herite, CORS, authentification, exposition reseau, outils MCP en ecriture.

## Questions ouvertes

- ADR-0016 a accepter avant developpement.
