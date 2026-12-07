# Revue lead dev - US-14 - Reimporter sans doublon

| Champ | Valeur |
|---|---|
| Story | [US-14](./us.md) |
| Spec | [spec-technique.md](./spec-technique.md) |
| Date | 2026-12-07 |
| Verdict | **Approuvee** |

## Perimetre revu

- `src/DataDico/Features/Import/ApplyImport/ApplyImportHandler.cs` (upsert, `no-changes`), `Features/Import/ImportDiff.cs` (comparaison canonique), `Shared/Catalog/CatalogMapping.cs`, `Shared/Contract/SnapshotNormalizer.cs`.
- `Shared/Catalog/CatalogDbContext.cs:40,49` et migration `20261207214836_Initial` : index uniques `(SourceId, Schema, Name)` et `(ObjectId, Name)`, collation BINARY (aucune `NOCASE`), coherente avec l'identite ordinale d'ADR-0005.
- Tests : `ImportTests.cs` (`ApplyImportTests.Reimport_is_idempotent`, `Changes_are_applied_retired_and_reactivated_preserving_ids`, `Objects_outside_scope_are_untouched`, `Incomplete_snapshot_never_retires`), `ResolveSourceTests.cs` (`ReimportTests.Homonyms_in_other_schema_and_source_are_untouched`).

## Commandes executees

| Commande | Resultat |
|---|---|
| `dotnet test tests/DataDico.Tests` | Reussi : 110 reussis, 0 echec, 0 ignore. Tests d'integration (`tests/DataDico.IntegrationTests`) non executes ici. |
| `dotnet test tests/DataDico.Tests --no-build --filter "FullyQualifiedName~DataDico.Tests.Import\|FullyQualifiedName~DataDico.Tests.Catalog\|FullyQualifiedName~SnapshotValidatorTests"` | Reussi : 41 reussis. |
| `npm test` (`src/DataDico.Web`) | Reussi : 5 fichiers, 13 tests. |
| `docker compose run --rm tests` | Non execute (execution Docker en cours ailleurs) ; resultat rapporte par l'orchestrateur. |

## Conformite

| Element | Constat |
|---|---|
| CA1 import rejoue | Le document est normalise (`SnapshotNormalizer`) puis compare a la forme canonique relue du catalogue (`CatalogMapping.ToSnapshotObject`, colonnes actives) : un document identique donne un diff vide -> `no-changes`, aucune ecriture, revision et `UpdatedAt` inchanges (`ApplyImportHandler.cs:59-63`). `Reimport_is_idempotent` compare une empreinte SQLite (ids, statuts, `Revision`, `UpdatedAt`, index, colonnes, alias) : echouerait si une ecriture ou un doublon apparaissait. |
| Identifiants stables | Upsert par `(schema, name)` puis par nom de colonne, y compris colonnes retirees reactivees (pas de nouvelle ligne, index unique respecte) ; `Changes_are_applied_retired_and_reactivated_preserving_ids` verifie la conservation de l'id. |
| CA2 homonymes isoles | Chargement limite a la source cible (`ApplyImportHandler.cs:55-57`), retraits limites a `scope.schemas` (`ImportDiff.cs`). `Homonyms_in_other_schema_and_source_are_untouched` : deux sources, deux schemas avec `customer`, empreinte des autres perimetres identique, 3 resultats distincts par `(sourceId, qualifiedName)`. |

## Constats bloquants

Aucun.

## Constats non bloquants

1. **Noms et emplacement des tests** differents de la spec (`Same_snapshot_twice_creates_no_duplicates_and_no_changes` -> `ApplyImportTests.Reimport_is_idempotent` ; `ReimportTests` est dans `ResolveSourceTests.cs`) : ecart accepte.
2. **Dependance a US-13** : la garantie « un document = une source » repose aussi sur la correction du constat B1 d'[US-13](../US-13-associer-source-importee/revue.md) (association appliquee malgre une source creee avec la meme cle), hors perimetre de cette US.

## Validation finale R1

`docker compose run --rm --build tests` : 13 tests Vitest, 141 tests .NET unitaires/API et 22 tests d'integration MySQL et SQL Server reussis, aucun echec ni test ignore. Image reconstruite apres les corrections.
