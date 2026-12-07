# Revue lead dev - US-15 - Rechercher et lire le catalogue

| Champ | Valeur |
|---|---|
| Story | [US-15](./us.md) |
| Spec | [spec-technique.md](./spec-technique.md) |
| Date | 2026-12-07 |
| Verdict | **Approuvee** |

## Perimetre revu

- `src/DataDico/Features/Catalog/BrowseCatalog/` (`BrowseCatalogEndpoints.cs`, `SearchCatalogHandler.cs`, `GetObjectHandler.cs`), `Shared/Catalog/CatalogMapping.cs`, `Shared/Contract/SnapshotJson.cs`.
- Frontend : `features/catalog/CatalogView.vue`, `ObjectView.vue`, `catalogApi.ts` et leurs `*.spec.ts`.
- Tests : `tests/DataDico.Tests/Catalog/BrowseCatalogTests.cs`, `Import/ResolveSourceTests.cs` (`ReimportTests.Undocumented_filter_lists_objects_without_comment`, `Homonyms_in_other_schema_and_source_are_untouched`).

## Commandes executees

| Commande | Resultat |
|---|---|
| `dotnet test tests/DataDico.Tests` | Reussi : 110 reussis, 0 echec, 0 ignore. Tests d'integration (`tests/DataDico.IntegrationTests`) non executes ici. |
| `dotnet test tests/DataDico.Tests --no-build --filter "FullyQualifiedName~DataDico.Tests.Import\|FullyQualifiedName~DataDico.Tests.Catalog\|FullyQualifiedName~SnapshotValidatorTests"` | Reussi : 41 reussis. |
| `npm test` (`src/DataDico.Web`) | Reussi : 5 fichiers, 13 tests (dont `CatalogView.spec.ts`, `ObjectView.spec.ts`, `catalogApi.spec.ts`). |
| Verification manuelle (binaire local, `curl`) : import de `s.commandé` et `s.ligne` (FK `ligne -> commandé`), puis `GET /api/catalog/objects/{id}` | `ligne.foreignKeys[0].referencedObjectId` renseigne, mais `commandé.referencedBy = []` (constat B1). `GET /api/catalog/search?page=21474838&pageSize=100` -> 200 avec les objets de la page 1. |
| `docker compose run --rm tests` | Non execute (execution Docker en cours ailleurs) ; resultat rapporte par l'orchestrateur. |

## Conformite

| Element | Constat |
|---|---|
| Injection SQL | Aucune requete brute : LINQ EF uniquement ; `EF.Functions.Like(..., pattern, "\\")` avec `%`, `_`, `\` echappes (`SearchCatalogHandler.cs:38-39`, `:55-58`) ; teste par `Like_wildcards_are_escaped` (`a_b`, `%`). |
| Bornes | `q` <= 200, `page >= 1`, `pageSize` 1..100, `kind`, `filter` valides -> 400 (`Invalid_parameters_return_400`). Tri stable source / schema / nom avec `SourceId` departageant les libelles egaux ; `total` renvoye (`Paging_reports_total_without_silent_loss`). |
| CA1 recherche hors ligne puis detail | `Search_finds_objects_by_name_and_comment`, `Object_detail_exposes_columns_keys_and_navigable_relations` (colonnes, PK, FK avec `referencedObjectId`, `referencedBy`) ; `Create_from_document_is_browsable_and_not_configured` (aucun appel introspecteur). Sauf constat B1. |
| CA2 noms qualifies, filtres | `qualifiedName = schema.name`, `sourceName` ; filtres `undocumented` (actifs sans commentaire natif, ecart R1 accepte) et `retired` testes. |
| `GET /api/catalog/schemas` | Conforme (`Schemas_are_listed_with_counts`). |

## Constats bloquants initiaux (corriges)

### B1 - `referencedBy` vide pour les objets dont le nom est echappe en JSON (accents, `'`, `+`, `&`, `<`, `>`)

- **Fichier** : `src/DataDico/Features/Catalog/BrowseCatalog/GetObjectHandler.cs:21`.
- **Probleme** : le pre-filtre `s.ForeignKeysJson.Contains(o.Name)` compare le nom brut a du JSON produit par `SnapshotJson.ToCanonical` (`JsonSerializerDefaults.Web`, encodeur par defaut) qui echappe les caracteres non ASCII et sensibles HTML (`commandé` est stocke `command\u00E9`). Le `Contains` echoue et la FK entrante n'est jamais examinee. Reproduit : `ligne -> commandé` ; `referencedObjectId` de la FK sortante est correct, mais `commandé.referencedBy` est vide.
- **Impact** : CA1 (« relations accessibles ») non respecte pour tout objet au nom accentue ou contenant ces caracteres - cas courant en MySQL francophone - et sans indication d'omission.
- **Correction attendue** : supprimer le pre-filtre textuel (ou comparer a la forme encodee, ex. `JsonEncodedText.Encode(o.Name)`), en conservant la comparaison ordinale apres desserialisation (`:23`) ; ajouter un test avec un objet reference au nom accentue.

## Constats non bloquants

1. **Debordement de pagination** - `SearchCatalogHandler.cs:30` n'impose pas de borne haute a `page` ; `(q.Page - 1) * q.PageSize` (`:64`) deborde en `int` au-dela de ~21,4 millions : `OFFSET` negatif traite comme 0 par SQLite, la page 1 est renvoyee sous un numero de page faux (verifie). Borner `page` (ex. <= 1 000 000) ou calculer en `long` avec controle.
2. **Cout du detail** - `GetObjectHandler.cs:16-17` charge le JSON des FK de tous les objets de la source a chaque detail (jusqu'a 50 000 objets) ; acceptable en R1, a indexer (table des references) si la volumetrie l'exige.
3. **UI** - `CatalogView.vue` n'expose pas le filtre `schema` ni la navigation par `GET /api/catalog/schemas` (fonction `catalogApi.schemas` inutilisee) ; l'API les supporte.
4. **`total` et page** lus par deux requetes hors transaction (`SearchCatalogHandler.cs:61-64`) : un import concurrent peut rendre `total` momentanement incoherent avec la page ; sans perte durable.
5. **Ecarts acceptes** - noms de tests differents de la spec ; `Paging_reports_total_without_silent_loss` utilise 30 objets / 4 pages au lieu de 60 / 3 ; `Undocumented_filter` dans `ReimportTests` ; filtre « non documente » R1 = commentaire natif vide.

## Suivi du constat bloquant

**Verdict limite a la correction : Approuvee** ; suite Docker reconstruite reussie (voir ci-dessous).

- `src/DataDico/Features/Catalog/BrowseCatalog/GetObjectHandler.cs:20-23` examine les FK des objets actifs sans prefiltre JSON brut et compare les noms apres deserialisation.
- `tests/DataDico.Tests/Catalog/BrowseCatalogTests.cs:101-114` exige la relation entrante vers `commandé` ; l'ancien prefiltre l'excluait. Mutation non executee.
- `dotnet test` : 137 tests unitaires reussis ; 22 tests d'integration ignores.
- `docker compose run --rm tests` : succes, 110 tests unitaires et 18 d'integration ; image ancienne, non probante pour les corrections actuelles. Les sources sont copiees dans l'image par `tests/Dockerfile`.

Constats bloquants restants dans ce perimetre : aucun. Constats non bloquants : aucun nouveau.

## Validation finale R1

`docker compose run --rm --build tests` : 13 tests Vitest, 141 tests .NET unitaires/API et 22 tests d'integration MySQL et SQL Server reussis, aucun echec ni test ignore. Image reconstruite apres les corrections.
