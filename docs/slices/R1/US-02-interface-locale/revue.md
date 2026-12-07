# Revue lead dev - US-02 - Ouvrir l'interface locale

| Champ | Valeur |
|---|---|
| Story | [US-02](./us.md) |
| Spec | [spec-technique.md](./spec-technique.md) |
| Date | 2026-12-07 |
| Verdict | **Approuvee** |

## Perimetre revu

- `Features/Hosting/EmbeddedUi/EmbeddedUiEndpoints.cs`, `README.md` ; `Features/Hosting/Startup/AppHost.cs` (ordre du pipeline, Kestrel).
- `Shared/Security/LocalRequestGuard.cs`.
- `DataDico.csproj` (manifeste embarque, cible `BuildWeb`), `src/DataDico.Web` (`vite.config.ts`, `App.vue`, `api/client.ts`).
- Tests : `tests/DataDico.Tests/Hosting/EmbeddedUiTests.cs`, `Security/LocalRequestGuardTests.cs`, `src/DataDico.Web/src/api/client.spec.ts`.

## Commandes executees

| Commande | Resultat |
|---|---|
| `dotnet test tests/DataDico.Tests --filter "Category!=Integration"` | Reussi : 110 reussis, 0 echec, 0 ignore (filtre sans effet, integration dans un projet separe). |
| `npm test` (`src/DataDico.Web`) | Reussi : 5 fichiers, 13 tests (dont `client.spec.ts` : en-tete `X-DataDico-Request`). |
| `docker compose run --rm --build tests` et `scripts/verify-published.sh` | Non executes ici ; resultat rapporte par l'orchestrateur. |

## Conformite

| Element | Constat |
|---|---|
| CA1 Vue + API sans Node | `ManifestEmbeddedFileProvider(assembly, "wwwroot")` (`EmbeddedUiEndpoints.cs:14`), repli SPA GET/HEAD hors `/api` acceptant `text/html` (`:42-54`, ordre `int.MaxValue`), `/api/**` inconnu -> 404 problem (`AppHost.cs:114-116`). `GenerateEmbeddedFilesManifest`, `EmbeddedResource wwwroot/**`, `BuildWeb` par defaut en Release (`DataDico.csproj:10-12`, `:31`, `:45-51`). Vite `outDir ../DataDico/wwwroot`, `emptyOutDir`. Navigation Sources / Operations / Import / Catalogue (`App.vue:5-8`). Tests : index, assets, repli SPA, 404 API non reecrit ; binaire publie verifie par `verify-published.sh`. |
| CA2 acces distant / Host / Origin | `ListenLocalhost` (`AppHost.cs:43`). `LocalRequestGuard` applique a toutes les requetes avant les fichiers statiques (`AppHost.cs:85`) : IP non loopback 403, Host hors liste 400, Origin etranger 403, mutation sans `X-DataDico-Request: 1` 403 ; aucune politique CORS. Les 4 cas sont testes (`LocalRequestGuardTests`), avec verification qu'aucune source n'est creee. |
| Comportement | 503 texte si interface absente (`EmbeddedUiEndpoints.cs:44-45`) ; `no-cache` sur `index.html`, cache long `immutable` sur `/assets/*` (`:33-34`, `:50`). |
| ADR | 0009 et 0012 respectes. |

## Constats bloquants

Aucun.

## Constats non bloquants

1. **Ecart accepte** : noms de tests differents de la spec pour certains cas (`Remote_client_is_refused`, `Foreign_host_header_is_refused`, etc.).
2. Couverture : la reponse 503 "Interface non construite" et les en-tetes `Cache-Control` (`EmbeddedUiEndpoints.cs:33-34`, `:44-45`, `:50`) ne sont pas testes.
3. `EmbeddedUiTests` echoue (au lieu d'etre ignore) si `wwwroot` n'a pas ete construit ; documente en tete de fichier (`EmbeddedUiTests.cs:7`) et satisfait par `tests/Dockerfile`.

## Validation finale R1

`docker compose run --rm --build tests` : 13 tests Vitest, 141 tests .NET unitaires/API et 22 tests d'integration MySQL et SQL Server reussis, aucun echec ni test ignore. Image reconstruite apres les corrections.
