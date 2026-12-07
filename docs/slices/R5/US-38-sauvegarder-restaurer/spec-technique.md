# Spec technique - US-38 - Sauvegarder et restaurer le dictionnaire

| Champ | Valeur |
|---|---|
| Story | [US-38](./us.md) |
| Increment | R5 |
| Statut | Prete |
| ADR | 0002, 0004, 0008 |
| Architecture commune | [ARCHITECTURE-R5](../ARCHITECTURE-R5.md) |
| Slice code | `src/DataDico/Features/Operations/BackupRestore` |

## Fichiers

- `Features/Operations/BackupRestore/BackupCommand.cs` : sous-commande `backup`.
- `BackupRestore/RestoreCommand.cs` : sous-commande `restore` (orchestration, confirmation).
- `BackupRestore/BackupValidator.cs` : validation d'un fichier candidat (en-tete, integrite, tables, migrations).
- `BackupRestore/CatalogFileReplacer.cs` : copie de securite, bascule journal, remplacement atomique.
- `BackupRestore/BackupRestoreMessages.cs`, `README.md`.
- `Shared/Catalog/InstanceLock.cs`, `Shared/Catalog/CatalogFiles.cs` (ARCHITECTURE-R5).
- `Features/Hosting/Startup/CommandLine.cs` : analyse des options `backup`/`restore` ; `Startup/AppHost.cs` et `Mcp/StdioHost` : prise du verrou d'instance partage.
- `docs/operations/sauvegarde-restauration.md`.
- Tests : `tests/DataDico.Tests/Operations/BackupRestore/*`.

Aucune nouvelle dependance : `Microsoft.Data.Sqlite` fournit `SqliteConnection.BackupDatabase`. Aucune migration.

## Contrats

```text
datadico backup  --out <file>  [--data-dir <dir>] [--force]
datadico restore --from <file> [--data-dir <dir>] [--yes]
```

- `--out` : chemin du fichier a produire ; refuse s'il existe sauf `--force` (code 2) ; refuse s'il est dans `<data-dir>` a la place de `catalog.db*` (code 2).
- `--from` : fichier existant, lisible.
- `--yes` : confirmation non interactive. Sans `--yes`, si stdin n'est pas un terminal -> code 2 `confirmation-required`.
- Codes de sortie : ARCHITECTURE-R5 (0, 1, 2, 3 `backup-newer-than-binary`, 4 `catalog-in-use`, 5 `invalid-backup`).
- Sortie stdout en fin de succes (texte, une cle par ligne) :
  - backup : `fichier`, `taille`, `migration` (derniere migration appliquee), `sources`, `objets`, `annotations`, `secrets : non inclus`.
  - restore : `restaure depuis`, `copie de securite`, `migration`, `sources`, `objets`, `annotations`, puis la liste `secretRef a configurer` (refs non resolubles par `SecretResolver` dans l'environnement courant).
- Erreurs sur stderr : `erreur <code> : <message>` (codes : `catalog-missing`, `output-exists`, `invalid-backup`, `backup-newer-than-binary`, `catalog-in-use`, `file-locking-disabled`, `confirmation-required`, `io-error`).

## Regles / Algorithme

### Backup (catalogue en cours d'utilisation autorise)

1. Resoudre `<data-dir>` (regle R1) ; `catalog.db` absent -> code 1 `catalog-missing` (ne jamais creer de catalogue).
2. Prendre le verrou d'instance **partage** (compatible avec `serve`/`mcp stdio` en cours ; seul `restore` l'exclut).
3. Ouvrir la source en lecture (`Mode=ReadOnly`, `Pooling=False`) et la destination `<dir(out)>/<name(out)>.tmp-<guid>` (`Pooling=False`).
4. `source.BackupDatabase(destination)` : API de sauvegarde en ligne SQLite (`sqlite3_backup_step(-1)`), copie toutes les pages en une passe sous verrou de lecture : instantane coherent incluant toute transaction commise (y compris celles encore dans le WAL), sans bloquer les ecrivains WAL. Une copie brute de `catalog.db` n'est jamais utilisee.
5. Sur la destination : `PRAGMA journal_mode = DELETE` (fichier autonome, sans `-wal`), `PRAGMA integrity_check` = `ok` sinon suppression et code 1.
6. Fermer, `File.Move(tmp, out, overwrite: --force)` ; droits 600 sur Unix (`File.SetUnixFileMode`). Toute erreur supprime le temporaire.
7. Contenu : `catalog.db` complet (sources avec `secretRef` seulement, objets, annotations, historique, `__EFMigrationsHistory`). Exclus : `secrets.json`, variables d'environnement, `snapshots/` (reproductibles par une nouvelle extraction ; documente).

### Restore

1. Resoudre `<data-dir>` et `--from` ; `--from` designant `catalog.db` du meme repertoire -> code 2.
2. **Validation avant tout effet de bord** (`BackupValidator`) sur une copie `<data-dir>/catalog.db.restore-<guid>.tmp` (meme volume que `catalog.db`, copie en flux, taille > 2 GiB -> `invalid-backup`) :
   - 16 premiers octets = `SQLite format 3\0`, sinon `invalid-backup` ;
   - ouverture `Mode=ReadOnly` : `PRAGMA integrity_check` = `ok` ;
   - tables requises presentes (`__EFMigrationsHistory`, `Sources`, tables d'objets et d'annotations du modele courant) ;
   - chaque `MigrationId` de la sauvegarde connu du binaire, sinon code 3 `backup-newer-than-binary` ; une sauvegarde plus ancienne est acceptee et migree au prochain demarrage (migrateur R1) ;
   - sauvegarde vide de `__EFMigrationsHistory` -> `invalid-backup`.
   Echec : suppression du temporaire, catalogue courant non touche.
3. Confirmation : sans `--yes`, afficher le resume (source, date, migration, comptes) et demander de saisir `restaurer` ; autre reponse -> code 2, rien modifie.
4. **Acces exclusif** : `DOTNET_SYSTEM_IO_DISABLEFILELOCKING` actif -> `file-locking-disabled` (code 4) ; verrou d'instance exclusif sans attente (echec -> code 4 `catalog-in-use`, message : arreter toutes les instances `serve`/`mcp stdio` et services) ; verrou de migration (`catalog.migrate.lock`, 30 s) ; defense : connexion au catalogue courant, `busy_timeout = 0`, `PRAGMA locking_mode = EXCLUSIVE`, `BEGIN EXCLUSIVE` (echec -> code 4).
5. Copie de securite du catalogue courant via `BackupDatabase` vers `<data-dir>/backups/catalog-before-restore-<yyyyMMddHHmmss>.db` (droits 600) ; echec -> code 1, rien remplace.
6. Bascule : sur la connexion exclusive, `PRAGMA wal_checkpoint(TRUNCATE)` puis `PRAGMA journal_mode = DELETE` (supprime `-wal`/`-shm`), fermeture, `ClearAllPools`.
7. Remplacement atomique : `File.Move(tmp, catalog.db, overwrite: true)` (rename meme volume) ; suppression de `catalog.db-wal`/`-shm` residuels ; reouverture : `PRAGMA journal_mode = WAL`, `integrity_check`.
8. Liberation des verrous, sortie stdout (comptes, `secretRef` a configurer). Les secrets ne sont ni restaures ni modifies : `secrets.json` et l'environnement restent tels quels.
9. En cas d'echec apres l'etape 7 (reouverture), message indiquant la copie de securite a restaurer par `datadico restore --from <copie>` ; code 1.

## Limites chiffrees

Taille max de sauvegarde acceptee : 2 GiB. Attente verrou d'instance exclusif : 0 s. Verrou de migration : 30 s. `busy_timeout` restore : 0. Copies de securite : conservees (pas de purge automatique ; documente). Confirmation : 1 saisie.

## Frontend

Aucun (spec fonctionnelle §7 : pas d'ecran d'administration).

## Securite

- Fichier de sauvegarde 600 (Unix) ; documente : il contient tout le dictionnaire (descriptions potentiellement sensibles), a stocker comme le catalogue.
- Aucun secret dans la sauvegarde (ADR-0008) : seuls les `secretRef` ; la sortie liste les refs, jamais de valeurs.
- Pas d'execution de contenu de la sauvegarde hors SQLite en lecture seule avant validation ; aucun chemin extrait du fichier n'est utilise.
- Remplacement seulement en acces exclusif ; temporaires dans `<data-dir>` (jamais `/tmp`, ADR-0002).

## Tests

| Critere | Test |
|---|---|
| CA1 instantane coherent incluant les ecritures commises, sans copie brute | `BackupTests.Backup_during_concurrent_writes_includes_committed_rows` (instance `DataDicoFactory` en cours, ecrivain continu en WAL sans checkpoint ; sauvegarde ; chaque ligne commise avant le debut de la sauvegarde est presente, `integrity_check` ok, aucune ligne partielle) ; `BackupTests.Backup_includes_rows_only_in_wal` (`wal_autocheckpoint=0`, lignes non checkpointees presentes alors qu'une copie brute du `.db` ne les contient pas) ; `BackupTests.Backup_output_is_standalone_delete_journal_and_600` ; `BackupTests.Backup_refuses_existing_output_without_force` (code 2) ; `BackupTests.Backup_without_catalog_exits_1_and_creates_nothing` ; `BackupTests.Backup_contains_secret_refs_but_no_secret_values` (secret dans `secrets.json` et env : valeur absente des octets du fichier). |
| CA2 restauration exclusive confirmee -> objets et annotations retrouves ; secrets separes | `RestoreTests.Restore_recovers_objects_and_annotations_without_secrets` (sauvegarde, modification puis suppression d'annotations, restore `--yes`, demarrage `DataDicoFactory` : objets et annotations identiques a la sauvegarde, `secretRef a configurer` liste les refs non resolubles, `secrets.json` inchange) ; `RestoreTests.Restore_creates_safety_copy_before_replace` ; `RestoreTests.Older_backup_is_migrated_on_next_start` ; `RestoreTests.Interactive_confirmation_requires_typing_restaurer` (autre saisie : code 2, catalogue inchange) ; `RestoreTests.Non_interactive_without_yes_exits_2`. |
| CA3 fichier invalide refuse avant remplacement, catalogue intact | `RestoreTests.Invalid_or_newer_backup_refused_before_replace` (theorie : fichier texte, SQLite tronque/corrompu, base sans `__EFMigrationsHistory`, migration inconnue -> codes 5/5/5/3 ; SHA-256 de `catalog.db` identique avant/apres, aucun temporaire restant, aucune copie de securite creee) ; `RestoreTests.Backup_over_size_limit_is_refused`. |
| CA3 catalogue encore utilise -> refus avant remplacement | `RestoreTests.Restore_refused_when_instance_lock_held_catalog_unchanged` (processus `serve` reel, ou verrou partage pris par le test : code 4, hash inchange) ; `RestoreTests.Restore_refused_when_sqlite_connection_open_without_instance_lock` (connexion SQLite en transaction : code 4) ; `RestoreTests.Restore_refused_when_file_locking_disabled` ; `InstanceLockTests.Shared_locks_coexist_exclusive_is_refused` (deux processus). |

## Hors perimetre

Sauvegarde planifiee, rotation/purge, chiffrement de la sauvegarde, sauvegarde des secrets ou des instantanes, restauration partielle (par source), ecran d'administration, sauvegarde distante.
