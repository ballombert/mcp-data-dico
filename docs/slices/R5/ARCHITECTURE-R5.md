# Architecture technique commune - R5 Exploitation durable

Statut : Prete. ADR appliques : 0002, 0003, 0004, 0007, 0008, 0009, 0013. Complete [ARCHITECTURE-R1](../R1/ARCHITECTURE-R1.md) ; les specs R5 referencent ce document.

## Perimetre

- US-04 : execution de `datadico serve` sous systemd (Linux), launchd (macOS) et Windows Service, documentee, sans installation automatique ; arret propre.
- US-38 : commandes `datadico backup` et `datadico restore` (pas d'ecran d'administration, spec fonctionnelle §7).

Aucun nouvel ADR : ADR-0002 prevoit deja le fonctionnement en service documente sans installation privilegiee, ADR-0004 le fichier unique `catalog.db` en WAL.

## Arborescence

```text
src/DataDico/
  Features/Hosting/ServiceMode/        US-04 : ServiceModeExtensions, GracefulShutdownService, README.md
  Features/Operations/BackupRestore/   US-38 : BackupCommand, RestoreCommand, BackupValidator, CatalogFileReplacer, README.md
  Features/Hosting/Startup/CommandLine.cs        sous-commandes backup / restore ajoutees
  Shared/Catalog/InstanceLock.cs       verrou d'instance (utilise par Startup, Mcp/StdioHost, BackupRestore)
  Shared/Catalog/CatalogFiles.cs       chemins catalog.db, -wal, -shm, verrous, dossier backups/
deploy/
  systemd/datadico.service
  launchd/com.datadico.serve.plist
  windows/install-service.ps1          exemple commente, jamais execute par le programme
docs/operations/
  service.md                           systemd, launchd, Windows Service
  sauvegarde-restauration.md           backup / restore, secrets a reconfigurer
  recette-service.md                   recette manuelle macOS / Windows
tests/service/systemd/                 Dockerfile + run.sh (profil compose `service`)
```

## Repertoire de donnees (rappel ADR-0002 et ajouts R5)

```text
<data-dir>/
  catalog.db, catalog.db-wal, catalog.db-shm
  catalog.migrate.lock          verrou de migration (R1)
  catalog.instance.lock         verrou d'instance (R5, ci-dessous)
  snapshots/                    instantanes d'extraction (R1)
  backups/                      copies de securite automatiques avant restauration (R5)
  secrets.json                  optionnel, 600 (ADR-0008) ; jamais sauvegarde par `backup`
```

En service, `--data-dir` est **toujours** passe explicitement : le repertoire utilisateur par defaut d'un compte de service n'est pas celui de l'administrateur.

## Verrou d'instance (`Shared/Catalog/InstanceLock`)

- Fichier `<data-dir>/catalog.instance.lock`, ouvert par `FileStream(path, FileMode.OpenOrCreate, FileAccess.Read, share, bufferSize: 1, FileOptions.None)`.
  - **Partage** (`FileShare.ReadWrite`) : pris au demarrage par `serve`, `mcp stdio` et `backup`, conserve toute la vie du processus ; plusieurs instances coexistent (US-37).
  - **Exclusif** (`FileShare.None`) : pris par `restore` sans attente ; echec -> `catalog-in-use`.
- Semantique : Windows = partage natif des handles ; Unix = `flock` consultatif (`LOCK_SH` / `LOCK_EX | LOCK_NB`) applique par .NET (`SafeFileHandle.Unix`). Le verrou est libere par le systeme a la mort du processus (pas de verrou orphelin).
- Si la variable `DOTNET_SYSTEM_IO_DISABLEFILELOCKING` est active, .NET ne verrouille plus : `restore` le detecte et refuse (`file-locking-disabled`).
- Defense supplementaire pour `restore` : ouverture SQLite du catalogue courant avec `PRAGMA locking_mode = EXCLUSIVE` + `BEGIN EXCLUSIVE` et `busy_timeout = 0` ; echec -> `catalog-in-use` (couvre une instance anterieure a R5 sans verrou d'instance).
- Si US-37 a deja introduit un verrou equivalent, `InstanceLock` le reutilise au lieu d'en creer un second (meme fichier, meme semantique).

## Ligne de commande (extension de US-01)

```text
datadico [serve] [--data-dir <dir>] [--port <1024-65535>]
datadico mcp stdio [--data-dir <dir>]
datadico backup --out <file> [--data-dir <dir>] [--force]
datadico restore --from <file> [--data-dir <dir>] [--yes]
```

| Code de sortie | Signification |
|---|---|
| 0 | succes (y compris arret propre du service) |
| 1 | erreur d'execution (port occupe, E/S, catalogue absent pour `backup`) |
| 2 | usage invalide (commande/option inconnue, confirmation requise en non interactif) |
| 3 | catalogue ou sauvegarde de version superieure au binaire |
| 4 | `catalog-in-use` (restauration refusee) |
| 5 | `invalid-backup` (fichier de sauvegarde invalide) |

Les messages de `backup`/`restore` vont sur stderr (diagnostics) et stdout (resume final) ; aucun secret n'est accepte en argument (ADR-0008).

## Arret propre (commun)

`HostOptions.ShutdownTimeout = 20 s`. A `ApplicationStopping` : refus des nouvelles requetes (Kestrel), annulation des extractions en cours (etat `cancelled`, `error.code = shutdown`), attente des transactions d'import en cours (courtes), fermeture des sessions MCP HTTP, puis `GracefulShutdownService.StopAsync` : `PRAGMA wal_checkpoint(TRUNCATE)` best effort (`busy_timeout` 2 s), `SqliteConnection.ClearAllPools()`, liberation du verrou d'instance, journal `Arret propre`.

## Strategie de test

- `tests/DataDico.Tests` : unitaires et processus (`DataDicoProcess` : lance `dotnet DataDico.dll` avec repertoire temporaire, signaux Unix via `kill -TERM`).
- `tests/service/systemd` : conteneur Debian avec systemd PID 1 (`docker compose --profile service run --rm service-tests` ; `cgroupns: host`, `/sys/fs/cgroup` monte, `tmpfs: /run, /run/lock`, `privileged: true` seulement si l'hote Docker l'exige ; profil hors de la commande de reference `docker compose run --rm tests`) ; installe le binaire `linux-x64` publie et l'unite `deploy/systemd/datadico.service`.
- macOS (launchd) et Windows (Service) : recette manuelle `docs/operations/recette-service.md` (pas d'agent CI de ces OS en R5), plus tests unitaires de configuration (`plist` valide, script PowerShell analyse par `PSScriptAnalyzer` si disponible, sinon revue).
