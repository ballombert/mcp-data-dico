# Revue lead dev - US-01 - Utiliser un executable autonome

| Champ | Valeur |
|---|---|
| Story | [US-01](./us.md) |
| Spec | [spec-technique.md](./spec-technique.md) |
| Date | 2026-12-07 |
| Verdict | **Approuvee** |

## Perimetre revu

- `src/DataDico/Program.cs`, `Features/Hosting/Startup/` (`CommandLine.cs`, `DataDirectory.cs`, `AppHost.cs`, `HealthEndpoints.cs`, `README.md`).
- `Shared/Catalog/CatalogDatabase.cs` (migrations sous verrou, controle de compatibilite).
- `src/DataDico/DataDico.csproj`, `scripts/publish.sh`, `scripts/publish.ps1`, `scripts/verify-published.sh`, `tests/published/Dockerfile`, `tests/published/check.sh`.
- Tests : `tests/DataDico.Tests/Hosting/HostingTests.cs` (`CommandLineTests`, `StartupTests`), `Sources/DeclareSourceTests.cs` (`Sources_survive_restart`).

## Commandes executees

| Commande | Resultat |
|---|---|
| `dotnet test tests/DataDico.Tests --filter "Category!=Integration"` | Reussi : 110 reussis, 0 echec, 0 ignore (4 s). Le filtre est sans effet : aucun trait `Category` dans `DataDico.Tests` ; les tests d'integration sont dans le projet separe `tests/DataDico.IntegrationTests`, non execute ici. Une premiere tentative a echoue a la restauration (`DataDico.csproj.nuget.g.props already exists`, build concurrent) ; relance sans modification : verte. |
| `npm test` (`src/DataDico.Web`) | Reussi : 5 fichiers, 13 tests. |
| `docker compose run --rm --build tests` (MySQL + SQL Server) et `scripts/verify-published.sh` | Non executes dans cette revue (execution Docker en cours ailleurs) ; resultat rapporte par l'orchestrateur. |

## Conformite

| Element | Constat |
|---|---|
| CA1 executable sans runtime | `DataDico.csproj:16-21` (`SelfContained`, `PublishSingleFile`, `IncludeNativeLibrariesForSelfExtract`), `InvariantGlobalization=false` (`:11`). `publish.sh`/`publish.ps1` construisent Vue puis publient les 5 RID de l'ADR-0002. `verify-published.sh` lance le binaire hote et le binaire `linux-x64` dans `debian:bookworm-slim` (absence de `dotnet`/`node` verifiee `tests/published/Dockerfile:8`), controle `/api/health`, `index.html` et chaque asset. |
| CA2 catalogue conserve / incompatibilite signalee | Persistance : `DeclareSourceTests.Sources_survive_restart` (deux hotes successifs, meme repertoire). Version plus recente : `CatalogDatabase.cs:29-33` refuse avant `MigrateAsync`, `Program.cs:43-46` -> code 3 ; teste par `StartupTests.Catalog_from_newer_version_is_refused`. |
| Ligne de commande | `CommandLine.cs` conforme (serve par defaut, `--version`/`--help`, code 2 sur erreur, port 1024-65535, defaut 5178). Priorite `--data-dir` > `DATADICO_DATA_DIR` > dossier OS ; droits 700 testes (`Data_dir_is_private`). |
| Demarrage | WAL + `busy_timeout=5000` (`CatalogDatabase.cs:38`, `:71`), verrou `catalog.migrate.lock` 30 s, `catalog-locked`, Kestrel loopback, URL ecrite sur la console. `GET /api/health` renvoie `status`, `version` (0.1.0), `catalogSchemaVersion`. |
| ADR | VSA respectee (slice `Features/Hosting/Startup`, catalogue dans `Shared/Catalog` justifie). |

## Constats bloquants

Aucun.

## Constats non bloquants

1. **Ecart accepte** : `CatalogMigrator` est implemente par `CatalogDatabase.MigrateAsync` (`Shared/Catalog/CatalogDatabase.cs:23`) ; noms de tests differents de la spec (`Catalog_from_newer_version_is_refused`, `Sources_survive_restart`).
2. `Program.cs:48` : tout `IOException` survenant dans `InitializeAsync` (y compris la purge des instantanes, `AppHost.cs:111`) est rapporte comme `catalog-locked`. Diagnostic potentiellement trompeur ; restreindre au depassement du verrou (exception dediee levee par `AcquireLockAsync`).
3. `CatalogDatabase.cs:49` : verrou `FileShare.None` + `DeleteOnClose`. Sous Unix, la suppression du fichier a la liberation laisse une fenetre ou deux processus peuvent verrouiller deux inodes differents. Impact limite (EF Core verrouille aussi ses migrations SQLite) ; preferer un fichier de verrou non supprime.
4. `DataDirectory.cs:35` : `chmod 700` est applique aussi a un repertoire existant passe par `--data-dir` (la spec ne prevoit 700 qu'a la creation). Un repertoire partage existant serait silencieusement restreint.
5. Couverture : le cas `--data-dir` sans valeur (spec, ligne Bornes) n'est pas dans `CommandLineTests.Invalid_arguments_throw` (`HostingTests.cs:31-38`) bien que gere (`CommandLine.cs:57`) ; les codes de sortie 1 (port occupe) et 3 de `Program.Main` ne sont pas testes de bout en bout.
6. `Features/Hosting/Startup/README.md` n'a pas de section Tests (les autres README de slice en ont une).

## Validation finale R1

`docker compose run --rm --build tests` : 13 tests Vitest, 141 tests .NET unitaires/API et 22 tests d'integration MySQL et SQL Server reussis, aucun echec ni test ignore. Image reconstruite apres les corrections.
