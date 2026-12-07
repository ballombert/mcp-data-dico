# Spec technique - US-37 - Partager le catalogue sans perte concurrente

| Champ | Valeur |
|---|---|
| Story | [US-37](./us.md) |
| Increment | R3 |
| Statut | Prete |
| ADR | 0004, 0007, 0010, 0013 |
| Architecture commune | [ARCHITECTURE-R3](../ARCHITECTURE-R3.md) |
| Slice code | `src/DataDico/Shared/Catalog` |

Slice transverse : elle durcit l'acces au catalogue partage par `serve` (API + MCP HTTP) et N processus `mcp stdio`. Elle s'appuie sur le jeton de concurrence des annotations defini en R2 (US-16, US-20) et le verifie en multi-processus.

## Fichiers

- `Shared/Catalog/CatalogConnectionFactory.cs` (modifie ou cree) : chaine de connexion `Data Source=<data-dir>/catalog.db;Mode=ReadWriteCreate;Cache=Private;Pooling=True;Default Timeout=5;Foreign Keys=True`.
- `Shared/Catalog/CatalogConnectionInterceptor.cs` : `DbConnectionInterceptor.ConnectionOpened(Async)` -> `PRAGMA busy_timeout=5000; PRAGMA synchronous=NORMAL;`.
- `Shared/Catalog/CatalogTransactions.cs` : `BeginReadAsync(db, ct)` (transaction differee) et `BeginWriteAsync(db, ct)` (transaction `IMMEDIATE`).
- `Shared/Catalog/CatalogBusy.cs` : `static bool IsBusy(Exception)` (SQLite `SQLITE_BUSY`=5, `SQLITE_LOCKED`=6, codes etendus inclus, y compris encapsules dans `DbUpdateException`).
- `Shared/Catalog/CatalogMigrator.cs` (modifie) : verrou de migration robuste (voir algorithme).
- `Shared/Catalog/CatalogOptions.cs` : `DataDico:Catalog` (`BusyTimeoutSeconds`, `MigrationLockTimeoutSeconds`).
- `Shared/Http/ApiProblem.cs` / gestionnaire global d'exceptions (modifie) : `catalog-busy` -> 503.
- `Shared/Mcp/McpToolRunner.cs` (modifie) : `catalog-busy` pour les outils.
- `Shared/Catalog/README.md` : regles de concurrence (resume de cette spec).
- Handlers R1/R2 en ecriture (import, annotations, relations, sources) : remplacement de `BeginTransactionAsync` / `SaveChangesAsync` implicite par `CatalogTransactions.BeginWriteAsync` lorsqu'ils lisent avant d'ecrire. Aucun changement de contrat.
- Tests : `tests/DataDico.Tests/Shared/CatalogConcurrencyTests.cs`, `tests/DataDico.Tests/Shared/CatalogMigratorTests.cs` (complete), `tests/DataDico.Tests/Process/CatalogConcurrencyProcessTests.cs`, `tests/DataDico.Tests/Process/MigrationProcessTests.cs`.

## Contrats

| Situation | API (`serve`) | Outil MCP |
|---|---|---|
| Verrou d'ecriture non obtenu en 5 s (autre ecrivain, verrou durable) | `503` ProblemDetails `catalog-busy`, en-tete `Retry-After: 2`, aucun etat partiel | `isError`, code `catalog-busy` |
| Edition d'annotation ou de relation sans `If-Match` | `428` `if-match-required` (ADR-0015, inchange) | sans objet |
| Edition d'annotation ou de relation avec version perimee | `409` `annotation-conflict` avec l'etat courant (ADR-0015, inchange) | sans objet (outils en lecture) |
| Import avec revision perimee | `409` `preview-stale` (R1, inchange) | sans objet |
| Migration : verrou non obtenu en 30 s | sortie code 4, stderr `catalog-locked : une autre instance migre le catalogue <chemin>` | idem (processus stdio) |
| Migration : catalogue plus recent que le binaire | sortie code 3 `catalog-newer-than-binary` (R1) | idem |

Messages francais fixes ; jamais le message brut SQLite.

## Regles / Algorithme

### Connexions

1. Une connexion par unite de travail (portee DI) ; pas de connexion partagee entre threads ; pooling Microsoft.Data.Sqlite.
2. `Default Timeout=5` + `CommandTimeout(5)` EF : Microsoft.Data.Sqlite reessaie automatiquement sur BUSY/LOCKED jusqu'a ce delai ; `PRAGMA busy_timeout=5000` couvre les attentes internes SQLite. Au-dela : `SqliteException` BUSY/LOCKED -> `catalog-busy`. Pas de nouvelle tentative applicative (borne unique et previsible).
3. `journal_mode=WAL` est persistant : fixe par `CatalogMigrator` sous verrou a chaque demarrage (idempotent) et verifie (`PRAGMA journal_mode` doit renvoyer `wal`, sinon echec de demarrage `catalog-unavailable`). Les lecteurs ne bloquent pas l'ecrivain et inversement.

### Lectures

4. Chaque appel d'outil MCP et chaque lecture d'API multi-requetes ouvre une transaction differee courte (`BeginReadAsync`) : toutes ses requetes voient le meme instantane WAL, soit avant soit apres un commit concurrent, jamais un etat intermediaire.
5. Aucun cache applicatif du catalogue dans aucun processus : une lecture demarree apres un commit voit ce commit.

### Ecritures

6. Toute transaction d'ecriture est `BEGIN IMMEDIATE` (`SqliteConnection.BeginTransaction(deferred: false)` puis `db.Database.UseTransactionAsync`) : le verrou d'ecriture est pris au debut, ce qui evite l'echec non reessayable `SQLITE_BUSY` lors de la promotion d'une transaction de lecture.
7. Transactions courtes : aucune E/S externe (source, fichier, reseau) a l'interieur ; l'import (R1 US-12) reste la plus longue et est mono-transaction.
8. Concurrence optimiste (ADR-0015, livree en R2) : `AnnotationVersion` (sources, objets, colonnes) et `Version` (relations metier) sont des jetons `IsConcurrencyToken()` ; `If-Match` obligatoire ; `UPDATE ... WHERE Id=@id AND AnnotationVersion=@v` ; 0 ligne -> 409 `annotation-conflict` sans ecriture. US-37 n'ajoute pas de mecanisme : elle verifie par test qu'il couvre toutes les routes d'ecriture d'annotations et de relations, y compris entre processus distincts.
9. Erreur pendant une transaction (BUSY, annulation avant commit, exception) -> rollback complet ; l'annulation apres le debut du commit n'est plus observee (ADR-0010).

### Migrations

10. `CatalogMigrator.MigrateAsync(dataDir, ct)` :
    1. ouvrir/creer `<data-dir>/catalog.migrate.lock` avec `FileShare.None` ; si `IOException` de partage, reessayer toutes les 200 ms jusqu'a `MigrationLockTimeoutSeconds` (30 s) puis `catalog-locked` (code 4). Journal `Information` "attente du verrou de migration" apres 1 s d'attente.
    2. sous verrou : lire `__EFMigrationsHistory` ; migration inconnue du binaire -> `catalog-newer-than-binary` (code 3), aucune ecriture ; sinon appliquer les migrations en attente (`Database.MigrateAsync`) ; fixer WAL.
    3. liberer le verrou (fermeture du flux ; le fichier n'est pas supprime pour eviter une course). Un processus mort libere le verrou via le systeme d'exploitation : pas de verrou perime.
    4. Le transport (HTTP ou stdio) n'est demarre qu'apres le retour de `MigrateAsync` : une instance bloquee ne sert aucune requete.
11. Une seconde instance qui obtient le verrou apres la premiere ne trouve aucune migration en attente et poursuit sans ecriture de schema.

## Limites chiffrees

| Limite | Defaut | Bornes |
|---|---|---|
| Attente d'un verrou SQLite (`DataDico:Catalog:BusyTimeoutSeconds`) | 5 s | 1..30 |
| Attente du verrou de migration (`DataDico:Catalog:MigrationLockTimeoutSeconds`) | 30 s | 1..300 |
| Intervalle de nouvelle tentative du verrou de migration | 200 ms | fixe |
| `Retry-After` sur 503 `catalog-busy` | 2 s | fixe |

## Configuration client

Partage du catalogue : `serve` et chaque entree stdio des clients pointent le **meme** repertoire :

```json
{
  "servers": {
    "datadico": { "type": "stdio", "command": "/opt/datadico/datadico", "args": ["mcp", "stdio", "--data-dir", "/srv/datadico"] }
  }
}
```

```text
datadico serve --data-dir /srv/datadico
```

Ne pas placer le repertoire sur un partage reseau (NFS/SMB) : le mode WAL de SQLite exige un systeme de fichiers local (documente dans `docs/guides/clients-mcp.md`).

## Tests

Les tests multi-processus lancent `dotnet <sortie>/DataDico.dll` (`DataDicoProcess`) sur un repertoire temporaire commun ; variables `DataDico__Catalog__MigrationLockTimeoutSeconds` / `BusyTimeoutSeconds` abaissees si besoin ; delai global 60 s par test.

| Critere | Test |
|---|---|
| CA1 annotation visible apres commit par service et plusieurs stdio | `CatalogConcurrencyProcessTests.Annotation_saved_via_api_is_visible_to_running_stdio_processes` : processus `serve` + 2 processus `mcp stdio` deja initialises ; `PUT` d'une description via l'API ; puis `get_tables_context` sur chaque stdio et via `/mcp` renvoie la nouvelle description. `CatalogConcurrencyProcessTests.Concurrent_reader_never_sees_partial_import` : un stdio appelle en boucle `get_tables_context` sur 2 objets modifies par un meme import (2 000 objets) applique via l'API ; chaque reponse montre les 2 objets dans le meme etat (ancien/ancien ou nouveau/nouveau). `CatalogConcurrencyTests.Read_transaction_sees_single_snapshot` (unitaire : commit concurrent entre deux requetes d'une meme transaction de lecture invisible). |
| CA2 editions concurrentes : conflit, pas d'ecrasement | `CatalogConcurrencyProcessTests.Two_serve_processes_concurrent_annotation_edits_one_gets_409` : 2 processus `serve` (ports distincts, meme catalogue) lisent `AnnotationVersion = v`, puis editent en parallele avec `If-Match: "v"` ; exactement une reponse 200 et une 409 `annotation-conflict` ; valeur finale = celle du 200 ; `AnnotationVersion = v + 1`. `CatalogConcurrencyTests.Stale_version_never_overwrites` (unitaire, deux contextes). `CatalogConcurrencyTests.All_annotation_write_routes_require_version` (parcourt les endpoints `PUT`/`DELETE` d'annotations et de relations enregistres : sans `If-Match` -> 428, version perimee -> 409, jamais 200). |
| CA2 verrou durable : erreur bornee, pas d'ecrasement | `CatalogConcurrencyTests.Durable_write_lock_returns_catalog_busy_within_bound` : le test tient `BEGIN IMMEDIATE` sur une connexion brute ; `PUT` d'annotation -> 503 `catalog-busy`, `Retry-After`, en moins de 7 s ; apres liberation, valeur inchangee puis nouvel essai 200. `CatalogConcurrencyTests.Mcp_tool_returns_catalog_busy_when_reads_cannot_start` (fichier verrouille en mode exclusif `PRAGMA locking_mode=EXCLUSIVE` par le test -> `isError`, code `catalog-busy`). `CatalogConcurrencyTests.Readers_are_not_blocked_by_writer` (WAL : `search_tables` reussit pendant la transaction d'ecriture tenue). `CatalogConcurrencyTests.Wal_and_busy_timeout_are_configured` (`PRAGMA journal_mode` = `wal`, `PRAGMA busy_timeout` = 5000). |
| CA3 migrations serialisees ou instance bloquee explicitement | `MigrationProcessTests.Parallel_startups_apply_each_migration_once` : `serve` et 2 `mcp stdio` lances simultanement sur un repertoire vide ; tous deviennent operationnels (health 200, `initialize` reussi) ; `__EFMigrationsHistory` contient chaque migration une seule fois. `MigrationProcessTests.Held_migration_lock_blocks_startup_with_exit_4` : le test ouvre `catalog.migrate.lock` en `FileShare.None` ; `mcp stdio` avec `MigrationLockTimeoutSeconds=2` sort en code 4, stderr contient `catalog-locked`, stdout vide, `catalog.db` non modifie. `MigrationProcessTests.Blocked_instance_serves_nothing_before_migration` (`serve` bloque par le verrou : le port n'accepte pas de connexion avant liberation ; apres liberation, health 200). `CatalogMigratorTests.Second_migrator_finds_nothing_pending` (unitaire). `CatalogMigratorTests.Newer_catalog_blocks_startup` (R1, etendu au mode stdio : code 3). |

## Hors perimetre

Sauvegarde/restauration coherente (EF-15, increment ulterieur), catalogue sur systeme de fichiers reseau, verrous applicatifs distribues, fusion automatique d'editions concurrentes, nouvelles tentatives automatiques cote client.

## Questions ouvertes

- Une instance deja demarree ne re-verifie pas la version du schema si un binaire plus recent migre le catalogue pendant qu'elle tourne. Proposition : documenter l'arret de toutes les instances avant mise a jour du binaire ; une verification periodique pourra etre ajoutee si besoin.
