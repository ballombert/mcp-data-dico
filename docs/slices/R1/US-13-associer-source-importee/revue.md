# Revue lead dev - US-13 - Associer explicitement une source importee

| Champ | Valeur |
|---|---|
| Story | [US-13](./us.md) |
| Spec | [spec-technique.md](./spec-technique.md) |
| Date | 2026-12-07 |
| Verdict | **Approuvee** |

## Perimetre revu

- `src/DataDico/Features/Import/ResolveSource/SourceResolver.cs`, son usage dans `PreviewImportHandler.cs` et `ApplyImport/ApplyImportHandler.cs:28-52`.
- `Shared/Catalog/Entities.cs` (`SourceAlias`, `Source.IsConfiguredForConnection`), `CatalogDbContext.cs` (index uniques `Source.Key`, `SourceAlias.ExternalKey`). Ecart de fichier : `SourceAlias` est dans `Entities.cs` et non `SourceAliasEntity.cs` (sans impact).
- Frontend : `features/import/SourceResolution.vue`, `ImportView.vue`.
- Tests : `ImportTests.cs` (`Unknown_key_requires_resolution_and_lists_candidates_of_same_engine`, `Same_display_name_never_matches_automatically`, `Associate_creates_alias_used_by_next_imports`, `Engine_mismatch_is_refused`, `Concurrent_create_of_same_key_produces_one_source`), `ResolveSourceTests.Create_from_document_is_browsable_and_not_configured`.

## Commandes executees

| Commande | Resultat |
|---|---|
| `dotnet test tests/DataDico.Tests` | Reussi : 110 reussis, 0 echec, 0 ignore. Tests d'integration (`tests/DataDico.IntegrationTests`) non executes ici. |
| `dotnet test tests/DataDico.Tests --no-build --filter "FullyQualifiedName~DataDico.Tests.Import\|FullyQualifiedName~DataDico.Tests.Catalog\|FullyQualifiedName~SnapshotValidatorTests"` | Reussi : 41 reussis. |
| `npm test` (`src/DataDico.Web`) | Reussi : 5 fichiers, 13 tests. |
| Verification manuelle (binaire local, `curl`) : source declaree S1 ; apercu `associate` (cle `race`) vers S1 ; import `create` de la meme cle (S2) ; application de l'apercu `associate` | `200 applied`, alias `race -> S1` cree alors que `Source.Key = race` existe (S2). Apercu suivant : `match: key` vers S2. |
| `docker compose run --rm tests` | Non execute (execution Docker en cours ailleurs) ; resultat rapporte par l'orchestrateur. |

## Conformite

| Regle | Constat |
|---|---|
| 1-2 cle puis alias | `SourceResolver.cs:38-49`, comparaison ordinale (collation BINARY). Teste (`Associate_creates_alias_used_by_next_imports` : `match: alias`). |
| 3 resolution requise, jamais par libelle | `status: source-resolution-required`, candidats du meme moteur tries par libelle (`:54-58`). Teste (`Same_display_name_never_matches_automatically`, candidats filtres par moteur). |
| 4 `create` | Source creee avec `key`, libelle, moteur, base du document, sans hote/identifiant/secret -> `connectionStatus: not-configured` ; catalogue consultable et `Introspector.Calls == 0` (`Create_from_document_is_browsable_and_not_configured`). CA2 conforme. |
| 5 `associate` | `400 engine-mismatch` (`:66-67`, teste), `404 source-not-found`, `400 validation-failed` sans `targetSourceId` ; alias cree a l'application. Sauf constat B1. |
| 6 `resolution-ignored` | Implemente (`:46`), non teste. |
| ADR-0008 | Aucune donnee de connexion ni secret lu depuis le document. |

## Constats bloquants initiaux (corriges)

### B1 - L'application d'une association ne verifie pas qu'une source porte deja la cle

- **Fichier** : `src/DataDico/Features/Import/ApplyImport/ApplyImportHandler.cs:45-50`.
- **Probleme** : a l'application d'un apercu `associate`, seule l'existence d'un alias `ExternalKey` est verifiee (`:47`), pas celle d'une `Source.Key` egale a la cle du document (contrairement a la branche `create`, `:32`). Si une source a ete creee avec cette cle entre l'apercu et l'application, l'alias est quand meme cree (reproduit ci-dessus).
- **Impact** : le meme dictionnaire est importe dans deux sources (S1 via l'alias, S2 via la cle) : exactement le melange que l'US interdit ; l'alias devient inatteignable (la resolution par cle est prioritaire). Meme constat que B1 d'[US-12](../US-12-import-atomique/revue.md) (une seule correction).
- **Correction attendue** : dans la branche `Associate`, `return Stale()` si `Sources.Any(s => s.Key == doc.Source.Key)` ou `SourceAliases.Any(a => a.ExternalKey == doc.Source.Key)` ; test dedie (409 `preview-stale`, aucun alias, catalogue inchange).

## Constats non bloquants

1. **Avertissement `resolution-ignored`** non couvert par un test (regle 6).
2. **Frontend** - `SourceResolution.vue` n'a pas de test Vitest ; le choix « Associer » n'est propose que s'il existe des candidats du meme moteur, conforme a la regle 3.
3. **Noms de tests** differents de la spec (`Unknown_key_requires_resolution_even_with_same_label` -> `Same_display_name_never_matches_automatically`, etc.) : ecart accepte.

## Suivi du constat bloquant

**Verdict limite a la correction : Approuvee** ; suite Docker reconstruite reussie (voir ci-dessous).

- Correction commune avec US-12 : `src/DataDico/Features/Import/ApplyImport/ApplyImportHandler.cs:24,45-52` refuse la cle deja utilisee comme source ou alias dans la transaction.
- `tests/DataDico.Tests/Import/ImportTests.cs:262-276` exige 409, `preview-stale`, catalogue inchange et aucun alias apres creation concurrente de la cle. L'ancienne branche renvoyait 200 ; mutation non executee.
- `dotnet test` : 137 tests unitaires reussis ; 22 tests d'integration ignores.
- `docker compose run --rm tests` : succes, 110 tests unitaires et 18 d'integration ; image ancienne, non probante pour les corrections actuelles. Les sources sont copiees dans l'image par `tests/Dockerfile`.

Constats bloquants restants dans ce perimetre : aucun. Constats non bloquants : aucun nouveau.

## Validation finale R1

`docker compose run --rm --build tests` : 13 tests Vitest, 141 tests .NET unitaires/API et 22 tests d'integration MySQL et SQL Server reussis, aucun echec ni test ignore. Image reconstruite apres les corrections.
