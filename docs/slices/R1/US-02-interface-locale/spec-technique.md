# Spec technique - US-02 - Ouvrir l'interface locale

| Champ | Valeur |
|---|---|
| Story | [US-02](./us.md) |
| Increment | R1 |
| Statut | Prete |
| ADR | 0009, 0012 |
| Architecture commune | [ARCHITECTURE-R1](../ARCHITECTURE-R1.md) |
| Slice code | `src/DataDico/Features/Hosting/EmbeddedUi` |

## Fichiers

- `Features/Hosting/EmbeddedUi/EmbeddedUiEndpoints.cs` : fichiers statiques depuis `ManifestEmbeddedFileProvider(assembly, "wwwroot")`, `index.html` par defaut, repli SPA pour toute route GET hors `/api` acceptant `text/html`.
- `Shared/Security/LocalRequestGuard.cs` (voir US-35) applique a toutes les requetes.
- `DataDico.csproj` : `GenerateEmbeddedFilesManifest=true`, `<EmbeddedResource Include="wwwroot/**" />`, cible `BuildWeb` (`npm ci && npm run build` dans `src/DataDico.Web`) executee si `BuildWeb=true` (defaut en `Release`).
- Frontend : `src/DataDico.Web` (Vite, `build.outDir = ../DataDico/wwwroot`, `emptyOutDir`), `App.vue` avec navigation Sources / Operations / Import / Catalogue.

## Comportement

- Si l'interface n'a pas ete construite : la route `/` renvoie 503 texte `Interface non construite : executer npm run build`.
- Kestrel : `ListenLocalhost(port)` (IPv4 + IPv6 loopback uniquement).
- Les en-tetes `Cache-Control: no-cache` sur `index.html`, cache long sur `/assets/*` (noms haches par Vite).

## Tests

| Critere | Test |
|---|---|
| CA1 Vue + API sans Node | `EmbeddedUiTests.Serves_index_from_embedded_resources` (factory, verifie `<div id="app">`), `EmbeddedUiTests.Spa_fallback_serves_index_for_client_routes`, `EmbeddedUiTests.Api_404_is_not_rewritten_to_index` ; verification manuelle navigateur de l'executable publie. |
| CA2 acces distant / Host / Origin refuses | `LocalRequestGuardTests` (voir US-35) : IP distante -> 403, `Host: evil.example` -> 400, POST avec `Origin` etranger -> 403, POST sans `X-DataDico-Request` -> 403. |
