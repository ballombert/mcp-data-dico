# Spec technique - US-30 - Distinguer les limites de validation

| Champ | Valeur |
|---|---|
| Story | [US-30](./us.md) |
| Increment | R4 |
| Statut | Prete |
| ADR | 0004, 0005, 0011 (Proposee), 0015 (Proposee), 0017 (Proposee) |
| Architecture commune | [ARCHITECTURE-R4](../ARCHITECTURE-R4.md) |
| Slice code | `src/DataDico/Features/Analysis/ValidateSql` |

## Fichiers

- `Features/Analysis/ValidateSql/Resolution/CatalogEvidence.cs` : preuves disponibles pour une source (schemas importes, completude, anciennete, version serveur).
- `ValidateSql/SupportedSubset.cs` : table des constructions non supportees par dialecte (code `construct`).
- `ValidateSql/AnalysisBudget.cs` : compteur jetons / profondeur / objets / temps.
- Modifications : `SqlValidator.cs`, `ReferenceResolver.cs`, `TSqlQueryModelBuilder.cs`, `MySqlQueryModelBuilder.cs`.
- `Shared/Catalog/SourceImportedSchemaEntity.cs` + migration `AnalysisCatalogScope` (voir ARCHITECTURE-R4) ; ajout de `ServerVersion` a `SourceEntity`.
- Service d'application d'import (R1 `Features/Import/ApplyImport/ApplyImportHandler.cs`, ou `Shared/Sync/` si ADR-0015 est applique) : upsert de `SourceImportedSchemas` et de `Sources.ServerVersion` dans la meme transaction que l'import d'un `technical-snapshot`. Modification justifiee : seule cette etape connait `scope` ; aucun autre comportement d'import ne change.
- Frontend : `ValidationPanel.vue` (bloc "Limites de l'analyse").

## Contrats

Pas de nouvel endpoint. `validation.evidence` est renseigne :

```json
"evidence": {
  "lastImportedAt": "2026-11-02T10:00:00Z",
  "serverVersion": "8.4.3",
  "stale": false,
  "schemas": [ { "schema": "dd_sales", "complete": true, "importedAt": "2026-11-02T10:00:00Z" } ],
  "scopeKnown": true
}
```

Diagnostics `unsupported` : `{ "severity": "unsupported", "code": "unsupported-construct", "construct": "lateral", "message": "Construction non prise en charge : LATERAL.", "line": 4, "column": 6 }`.

Diagnostics `indeterminate` : `{ "severity": "indeterminate", "code": "catalog-incomplete", "reference": "dd_sales.order_x", "message": "Objet introuvable dans un catalogue importe incomplet pour le schema dd_sales : aucune conclusion possible." }`.

## Regles / Algorithme

### Constructions non supportees (`unsupported-construct`, statut `unsupported`)

Reconnues par le parseur mais hors du sous-ensemble controle de US-29 :

| `construct` | T-SQL | MySQL |
|---|---|---|
| `lateral` / `apply` | `CROSS APPLY`, `OUTER APPLY` | `LATERAL` |
| `table-function` | fonctions table (`STRING_SPLIT`, `OPENJSON`, TVF) | `JSON_TABLE` |
| `pivot` | `PIVOT`, `UNPIVOT` | - |
| `named-window` | `WINDOW w AS (...)` | `WINDOW w AS (...)` |
| `full-text` | `CONTAINS`, `FREETEXT`, `CONTAINSTABLE` | `MATCH ... AGAINST` |
| `for-xml-json` | `FOR XML`, `FOR JSON`, `FOR BROWSE` | - |
| `query-hint` | `OPTION (...)` | indices d'optimiseur `/*+ ... */` (les indices d'index `USE/FORCE/IGNORE INDEX` sont acceptes) |
| `table-sample` | `TABLESAMPLE` | - |
| `table-or-values-statement` | `VALUES` en table derivee | instructions `TABLE t`, `VALUES ROW(...)` |
| `grouping-sets` | `GROUPING SETS`, `CUBE` | - |
| `xml-method` | `.value()`, `.nodes()` | - |
| `other` | tout noeud ScriptDom / regle ANTLR non traduit par le builder (type de noeud dans `construct` = `other:<NomDuNoeud>`) | idem |

Regle de securite : le builder parcourt **tous** les noeuds ; tout type de noeud non liste comme gere produit `other:<type>`. Un test de garde verifie qu'aucun noeud n'est ignore silencieusement.

### Preuves de catalogue (`CatalogEvidence`)

Chargees une fois par analyse : `SourceImportedSchemas` de la source, `Sources.LastImportedAt`, `Sources.ServerVersion`.

- `scopeKnown` = au moins une ligne `SourceImportedSchemas`.
- `stale` = `CatalogStaleAfterDays > 0` et `LastImportedAt` plus ancien que ce nombre de jours (ou `LastImportedAt` null).
- Si toutes les references sont resolues : `stale` ajoute `warning catalog-stale` (statut inchange).

### Reference introuvable : `invalid` ou `indeterminate`

Pour un objet (ou une colonne d'un objet resolu) introuvable, dans cet ordre :

1. `scopeKnown = false` -> `indeterminate catalog-scope-unknown` ("Perimetre du dernier import inconnu ; reimporter un instantane").
2. Schema de la reference absent de `SourceImportedSchemas` -> `indeterminate schema-outside-imported-scope`.
3. Schema importe avec `complete = false` -> `indeterminate catalog-incomplete`.
4. `stale` -> `indeterminate catalog-stale`.
5. Sinon -> `error` (`unknown-object`, `unknown-column`, ... US-29).

Colonne introuvable sur un objet resolu : etapes 3 a 5 avec le schema de l'objet.

### References non resolubles par nature (`indeterminate`)

| Code | Cas |
|---|---|
| `system-object-not-in-catalog` | schemas systeme (`information_schema`, `performance_schema`, `mysql`, `sys` MySQL ; `sys`, `INFORMATION_SCHEMA` SQL Server) : non extraits en R1 |
| `default-schema-unknown` | SQL Server : objet non qualifie absent de `dbo` mais present dans un autre schema (schema par defaut de l'utilisateur inconnu hors ligne) |
| `identifier-case-ambiguous` | MySQL : schema/objet trouve seulement sans tenir compte de la casse (depend de `lower_case_table_names`), ou plusieurs correspondances insensibles a la casse |
| `star-from-unresolved` | colonne cherchee dans une relation dont la liste de colonnes est inconnue (relation elle-meme indeterminee) |
| `analysis-limit-reached` | budget depasse : jetons > 20 000, profondeur > 32, objets > 100, temps > 2 s (`detail` precise la limite) ; l'analyse s'arrete, statut `indeterminate` au minimum (ou `invalid` si une erreur a deja ete trouvee) |

Une reference indeterminee n'empeche pas la poursuite de la resolution des autres references (tous les diagnostics utiles sont fournis).

### Aucun plan

`PlanGate` (US-31) exige `validation.status == valid` ; `unsupported` et `indeterminate` donnent `plan.reason = not-eligible`. Avant US-31, aucun collecteur n'existe.

## Limites chiffrees

Budget : 20 000 jetons, profondeur 32, 100 objets, 2 s (`AnalysisBudget`, verifie dans l'ecouteur d'entree de regle ANTLR et dans le visitor ScriptDom) ; `CatalogStaleAfterDays` = 30.

## Frontend

`ValidationPanel.vue` : pour `unsupported` et `indeterminate`, encadre "L'analyse ne peut pas conclure" listant chaque motif (message + construction ou reference) et rappel que l'absence d'erreur n'est pas une validation ; bloc "Preuves du catalogue" (date du dernier import, schemas importes et completude, badge `obsolete` si `stale`).

## Securite

Pas d'acces reseau. Les preuves exposees ne contiennent que des noms de schemas et des dates (pas d'hote ni d'utilisateur, ADR-0008).

## Tests

| Critere | Test |
|---|---|
| CA1 construction non supportee -> `unsupported` avec motif, jamais `valid` | `SupportedSubsetTests.Unsupported_constructs_yield_unsupported_with_reason` (theorie : chaque ligne du tableau, deux dialectes) ; `TSqlQueryModelBuilderTests.Every_scriptdom_node_is_handled_or_reported` et `MySqlQueryModelBuilderTests.Every_rule_is_handled_or_reported` (parcours du corpus : aucun noeud ignore) ; `SqlValidatorTests.Unsupported_never_returns_valid`. |
| CA2 catalogue incomplet / obsolete / reference dynamique -> `indeterminate` explique | `CatalogEvidenceTests.Unresolved_reference_in_incomplete_schema_is_indeterminate`, `Unresolved_reference_with_stale_catalog_is_indeterminate`, `Unknown_scope_is_indeterminate`, `Schema_outside_imported_scope_is_indeterminate`, `Complete_fresh_catalog_gives_invalid` ; `ReferenceResolverTests.System_schema_reference_is_indeterminate`, `Mysql_case_only_match_is_indeterminate`, `Sqlserver_unqualified_non_dbo_is_indeterminate` ; `AnalysisBudgetTests.Depth_33_is_indeterminate_limit_reached` (et 32 = analyse), `Tokens_20001`, `Objects_101`, `Time_budget_exceeded` (horloge injectee). |
| CA2 aucun plan | `AnalyzeSqlTests.Indeterminate_and_unsupported_never_call_plan_collector` (`FakePlanCollector`, `requestPlan=true`, source activee apres US-31). |
| Migration et import | `ApplyImportTests.Import_records_scope_completeness_and_server_version` ; `ApplyImportTests.Enriched_dictionary_does_not_change_scope` (si R2 livre) ; `MigrationTests.AnalysisCatalogScope_upgrades_existing_catalog` (catalogue R3 -> scope inconnu). |
| Frontend | Vitest `ValidationPanel.spec.ts` : motifs `unsupported`/`indeterminate` affiches, badge `obsolete`. |

## Hors perimetre

Detection automatique d'obsolescence par comparaison a la source (R2 `SchemaDrift`) ; marquage manuel "catalogue obsolete" ; extraction des schemas systeme.
