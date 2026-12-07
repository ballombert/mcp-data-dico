# Spec technique - US-01 - Utiliser un executable autonome

| Champ | Valeur |
|---|---|
| Story | [US-01](./us.md) |
| Increment | R1 |
| Statut | Prete |
| ADR | 0002, 0003, 0004 |
| Architecture commune | [ARCHITECTURE-R1](../ARCHITECTURE-R1.md) |
| Slice code | `src/DataDico/Features/Hosting/Startup` |

## Fichiers

- `Features/Hosting/Startup/CommandLine.cs` : analyse des arguments.
- `Features/Hosting/Startup/DataDirectory.cs` : resolution et creation du repertoire de donnees.
- `Features/Hosting/Startup/AppHost.cs` : construction de la `WebApplication`, enregistrement des services et de toutes les slices.
- `Features/Hosting/Startup/HealthEndpoints.cs` : `GET /api/health`.
- `Shared/Catalog/CatalogMigrator.cs` : migrations sous verrou et controle de compatibilite.
- `src/DataDico/DataDico.csproj` : `PublishSingleFile`, `SelfContained`, `IncludeNativeLibrariesForSelfExtract`, `InvariantGlobalization=false`.
- `scripts/publish.sh` / `scripts/publish.ps1` : build Vue puis `dotnet publish` pour les RID de l'ADR-0002.

## Ligne de commande

```text
datadico [serve] [--data-dir <dir>] [--port <1024-65535>]
datadico --version | --help
```

- Commande absente = `serve`. Commande ou option inconnue : message sur stderr, code de sortie 2.
- `--port` defaut 5178 ; port occupe : message explicite, code 1.
- Repertoire : `--data-dir` > `DATADICO_DATA_DIR` > dossier utilisateur de l'OS (ADR-0002). Cree avec droits 700 sous Unix.

## Demarrage

1. Resoudre le repertoire, ouvrir `catalog.db` (WAL, busy_timeout 5000).
2. `CatalogMigrator.MigrateAsync` : verrou exclusif sur `catalog.migrate.lock` (attente max 30 s, sinon erreur `catalog-locked`). Si la base contient une migration inconnue du binaire : erreur `catalog-newer-than-binary`, code de sortie 3, aucune ecriture.
3. Demarrer Kestrel sur loopback ; ecrire l'URL sur la console.

`GET /api/health` -> `200 { "status": "ok", "version": "0.1.0", "catalogSchemaVersion": "<derniere migration>" }`.

## Tests

| Critere | Test |
|---|---|
| CA1 demarrage sans runtime | `scripts/verify-published.sh` : publie `osx-arm64`/`linux-x64`, lance le binaire avec un `--data-dir` temporaire, attend `/api/health` (verifie en conteneur `linux-x64` sans .NET : `tests/published/Dockerfile`, image `debian:bookworm-slim`). |
| CA2 catalogue conserve apres remplacement | `StartupTests.Catalog_persists_across_host_restarts` (deux hotes successifs sur le meme repertoire) ; `CatalogMigratorTests.Newer_catalog_blocks_startup` (migration inconnue inseree dans `__EFMigrationsHistory`). |
| Bornes | `CommandLineTests` : commande inconnue, port invalide, `--data-dir` manquant. |

## Hors perimetre

Mode `mcp stdio` (R3), installation en service (R5).
