# Revue lead dev - US-12 - Confirmer un import atomique

| Champ | Valeur |
|---|---|
| Story | [US-12](./us.md) |
| Spec | [spec-technique.md](./spec-technique.md) |
| Date | 2026-12-07 |
| Verdict | **Approuvee** |

## Perimetre revu

- `src/DataDico/Features/Import/ApplyImport/` (`ApplyImportEndpoints.cs`, `ApplyImportHandler.cs`), `Features/Import/PreviewStore.cs`, `Features/Import/ImportDiff.cs`, `DELETE /api/imports/{id}` dans `PreviewImportEndpoints.cs`.
- `Shared/Catalog/` (`CatalogDbContext.cs` : `Revision` jeton de concurrence, index uniques ; `CatalogDatabase.cs` : WAL, `busy_timeout`), migration `20261207214836_Initial`.
- Frontend : `features/import/ImportView.vue` (Appliquer / Abandonner).
- Tests : `tests/DataDico.Tests/Import/ImportTests.cs` (`ApplyImportTests`, `PreviewImportTests.Cancelled_preview_cannot_be_applied`), `Import/ApplyImportAtomicityTests.cs`.

## Commandes executees

| Commande | Resultat |
|---|---|
| `dotnet test tests/DataDico.Tests` | Reussi : 110 reussis, 0 echec, 0 ignore. Tests d'integration (`tests/DataDico.IntegrationTests`) non executes ici. |
| `dotnet test tests/DataDico.Tests --no-build --filter "FullyQualifiedName~DataDico.Tests.Import\|FullyQualifiedName~DataDico.Tests.Catalog\|FullyQualifiedName~SnapshotValidatorTests"` | Reussi : 41 reussis. |
| `npm test` (`src/DataDico.Web`) | Reussi : 5 fichiers, 13 tests. |
| Verification manuelle (binaire local, `curl`) : apercu `associate` vers S1, puis import `create` de la meme cle, puis application du premier apercu | `200 applied` au lieu de `409 preview-stale` (constat B1). |
| `docker compose run --rm tests` | Non execute (execution Docker en cours ailleurs) ; resultat rapporte par l'orchestrateur. |

## Conformite

| Element | Constat |
|---|---|
| CA1 tout ou rien | Une seule transaction (`ApplyImportHandler.cs:24`, `BeginTransactionAsync` -> `BEGIN IMMEDIATE` par defaut avec Microsoft.Data.Sqlite) et un seul `SaveChangesAsync` ; rollback par `Dispose` sur toute sortie anticipee. Ecritures uniquement via ce handler (aucune autre ecriture de `CatalogObjects` dans `src/`). Tests `Apply_makes_all_changes_visible` (nomme `Changes_are_applied_retired_and_reactivated_preserving_ids` / `First_import_creates_source_and_objects`) et `Failure_before_commit_rolls_back`. |
| CA2 abandon / apercu perime | `DELETE` idempotent 204 ; apercu consomme une seule fois (`TryTake`, `:14`) ; `Revision` comparee (`:44`) et jeton de concurrence EF ; creation concurrente de la meme cle -> 409 (`Concurrent_create_of_same_key_produces_one_source`). Tests `Cancelled_preview_cannot_be_applied`, `Stale_preview_returns_409`, `Preview_can_only_be_applied_once`. Sauf constat B1. |
| CA3 annulation apres commit | `CommitAsync(CancellationToken.None)` (`:84`), puis `MarkApplied` ; une nouvelle demande renvoie `409 preview-already-applied`. Test `Client_abort_after_commit_keeps_import_applied`. |
| Diff vide | `no-changes`, aucune ecriture, revision inchangee (`:59-63`). |

## Constats bloquants initiaux (corriges)

### B1 - Association appliquee alors qu'une source a ete creee entre-temps avec la meme cle

- **Fichier** : `src/DataDico/Features/Import/ApplyImport/ApplyImportHandler.cs:45-50` (branche `Matches.Associate`).
- **Probleme** : la spec (contrat, 409 `preview-stale` « ou source creee entre-temps avec la meme cle ») n'est appliquee que pour `create` (`:32` verifie `Sources.Key` et `SourceAliases`). Pour `associate`, seule l'existence d'un alias est verifiee (`:47`) ; la revision de la source cible ne change pas quand une autre source est creee. Reproduit : apercu A (`associate` vers S1), import `create` du meme document (source S2, `Key = race`), application de A -> `200 applied`, alias `race -> S1` cree. Le document est alors importe dans deux sources ; l'apercu suivant resout par cle vers S2 (`match: key`), l'alias vers S1 est mort.
- **Impact** : application silencieuse d'un apercu perime (CA2) et melange de deux dictionnaires (objectif d'US-13).
- **Correction attendue** : dans la branche `Associate`, renvoyer `Stale()` si `db.Sources.AnyAsync(s => s.Key == doc.Source.Key)` ou si un alias existe (factoriser avec `:32`) ; ajouter un test `Associate_preview_is_stale_when_key_created_meanwhile` (409, aucun alias, catalogue inchange).

## Constats non bloquants

1. **Diff recalcule non compare a l'apercu** - etape 2 de l'algorithme (« doit etre identique a l'apercu ») : le diff est recalcule (`:57`) mais pas compare a `preview.Diff`. Equivalent aujourd'hui car toute ecriture du catalogue passe par ce handler et incremente `Revision` ; a reprendre si une autre slice ecrit le catalogue (R2 annotations).
2. **Test d'atomicite faible** - `ApplyImportAtomicityTests.cs:13-19` leve dans `SavingChangesAsync`, avant toute commande SQL : le test passerait aussi sans transaction explicite. Un `DbCommandInterceptor` levant apres N commandes prouverait le rollback d'ecritures partielles.
3. **Contention** - `busy_timeout=5000` (`CatalogDatabase.cs:71`) : un second import pendant l'application d'un gros document (50 000 objets) peut echouer en `SQLITE_BUSY` -> 500, l'apercu etant deja consomme.
4. **`DbUpdateException` code 19 -> 409** (`:78`) : toute violation de contrainte (y compris un bug, ex. NOT NULL) est presentee comme `preview-stale`, ce qui masque la cause ; journaliser l'exception.
5. **UI** - apres un 409 `preview-stale`, `ImportView.vue:47-53` laisse l'apercu affiche avec *Appliquer* actif (un second clic donne 404) ; proposer de relancer l'apercu. Pas d'action d'annulation pendant l'application (CA3 couvert cote serveur uniquement). Aucun test Vitest pour l'import.
6. **Noms de tests** differents de la spec (ecart accepte).

## Suivi du constat bloquant

**Verdict limite a la correction : Approuvee** ; suite Docker reconstruite reussie (voir ci-dessous).

- `src/DataDico/Features/Import/ApplyImport/ApplyImportHandler.cs:24,45-52` verifie dans la transaction l'existence de la cle comme source ou alias avant association.
- `tests/DataDico.Tests/Import/ImportTests.cs:262-276` reproduit la creation entre apercu et application et exige 409, `preview-stale`, catalogue inchange et aucun alias. L'ancienne branche renvoyait 200 ; mutation non executee.
- `dotnet test` : 137 tests unitaires reussis ; 22 tests d'integration ignores.
- `docker compose run --rm tests` : succes, 110 tests unitaires et 18 d'integration ; image ancienne, non probante pour les corrections actuelles. Les sources sont copiees dans l'image par `tests/Dockerfile`.

Constats bloquants restants dans ce perimetre : aucun. Constats non bloquants : aucun nouveau.

## Validation finale R1

`docker compose run --rm --build tests` : 13 tests Vitest, 141 tests .NET unitaires/API et 22 tests d'integration MySQL et SQL Server reussis, aucun echec ni test ignore. Image reconstruite apres les corrections.
