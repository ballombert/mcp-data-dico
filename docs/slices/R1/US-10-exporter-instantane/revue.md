# Revue lead-dev - US-10 Exporter l'instantane

**Verdict : Approuvee** (avec remarques non bloquantes)

## Commandes executees

| Commande | Resultat |
|---|---|
| `dotnet test tests/DataDico.Tests` | Reussi : 110 reussis, 0 echec, 0 ignore (4 s) |
| `dotnet test` filtre (Sources, Extraction, SourceError, OperationRegistry, SecretLeak, ContractSchema, SecretResolver) | Reussi : 48/48 |
| `npm test` (src/DataDico.Web) | Reussi : 5 fichiers, 13 tests |
| Integration MySQL + SQL Server (Docker) | Non execute ici ; resultat rapporte par l'orchestrateur |

## Conformite

| Critere | Code | Test | Statut |
|---|---|---|---|
| CA1 telechargement d'un JSON valide contre le contrat 1.0 | `ExportSnapshotEndpoints.cs`, `SnapshotStore.cs:9-38` (ecriture `.tmp` + `File.Move`) | `Extraction_runs_in_background_and_produces_valid_snapshot`, `ContractSchemaTests.Examples_are_valid` | OK |
| CA2 aucun hote, utilisateur ni secret dans l'instantane | `source` limite a key/displayName/engine/database/serverVersion ; JSON Schema `additionalProperties:false` | assertions dans le test d'extraction, `SecretLeakTests` | OK |
| GET de telechargement sans en-tete CSRF | `LocalRequestGuard` ne controle que les methodes non GET/HEAD/OPTIONS | - | OK |
| Export sans effet sur le catalogue | export et extraction n'injectent pas le `DbContext` | `CatalogObjects.Count()==0` seulement | OK (code) |

## Constats bloquants

Aucun.

## Constats non bloquants

- `Export_does_not_change_catalog` non teste sur un catalogue existant : utiliser `TestApp.CatalogFingerprint()` avant/apres.
- Pas de test du nom de fichier (`Slug`) ni de la purge a 7 jours (`SnapshotStore.PurgeOlderThan`).
- Une operation evincee du registre rend son instantane inaccessible (404) bien que le fichier existe encore.
- Ecart accepte : certains noms de tests different de la spec.

## Validation finale R1

`docker compose run --rm --build tests` : 13 tests Vitest, 141 tests .NET unitaires/API et 22 tests d'integration MySQL et SQL Server reussis, aucun echec ni test ignore. Image reconstruite apres les corrections.
