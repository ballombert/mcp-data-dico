# Spec technique - US-32 - Lire un plan estime MySQL

| Champ | Valeur |
|---|---|
| Story | [US-32](./us.md) |
| Increment | R4 |
| Statut | Prete |
| ADR | 0006, 0008, 0011 (Proposee), 0013, 0017 (Proposee) |
| Architecture commune | [ARCHITECTURE-R4](../ARCHITECTURE-R4.md) |
| Slice code | `src/DataDico/Features/Analysis/EstimatedPlan` |

## Fichiers

- `Features/Analysis/EstimatedPlan/MySql/MySqlPlanCollector.cs` (`IPlanCollector`, `Engine = "mysql"`).
- `EstimatedPlan/MySql/MySqlExplainJsonReader.cs` : JSON `EXPLAIN` (format 1) -> `PlanSummary`.
- `EstimatedPlan/PlanField.cs`, `PlanSummary.cs` (`PlanNode`, `PlanWarning`), `PlanErrorMapper.MySql.cs`.
- `Shared/Introspection/MySql/MySqlConnectionFactory` (R1) reutilise pour construire le `MySqlConnectionStringBuilder` (pas de nouvelle logique de secret).
- Frontend : `features/analysis/PlanPanel.vue`, `PlanTree.vue`.
- Integration : `tests/DataDico.IntegrationTests/Analysis/MySqlPlanTests.cs`, script `tests/DataDico.IntegrationTests/Analysis/sql/mysql-analysis.sql`.

## Contrats

`plan` disponible :

```json
{ "requested": true, "state": "available", "format": "mysql-explain-json", "isEstimate": true,
  "costUnit": "mysql-cost-unit", "collectedAt": "...", "rawBytes": 1834, "raw": "{...}",
  "summary": {
    "totalEstimatedCost": 3.25,
    "nodes": [
      { "id": 1, "parentId": null, "operator": "nested-loop" },
      { "id": 2, "parentId": 1, "operator": "table-access", "object": "dd_analysis.orders", "alias": "o",
        "accessType": "ALL", "possibleKeys": ["ix_orders_date"], "key": null, "usedKeyParts": [],
        "estimatedRowsPerScan": 120, "estimatedRowsProduced": 12, "filteredPercent": 10.0,
        "estimatedCost": 12.25, "readCost": 11.0, "evalCost": 1.25, "usingIndex": false,
        "usingTemporary": false, "usingFilesort": false }
    ],
    "warnings": [ { "code": "full-scan", "message": "Parcours complet de dd_analysis.orders." } ],
    "messages": ["Impossible WHERE"],
    "nodesTruncated": false
  } }
```

Dans cet exemple `key: null` signifie que MySQL a fourni la cle `key` a `null` ; une propriete absente du JSON moteur est omise (`PlanField<T>`).

## Regles / Algorithme

### Collecte

1. Prerequis : `PlanGate` a autorise (US-31), `validation.status == valid`, texte valide sans `;` final.
2. `MySqlConnectionStringBuilder` : parametres de la source + secret resolu ; `Pooling = false`, `ConnectionTimeout = 10`, `DefaultCommandTimeout = PlanCommandTimeoutSeconds (15)`, `AllowUserVariables = false`, `AllowLoadLocalInfile = false`, `ApplicationName = "DataDico-plan"`, `PersistSecurityInfo = false`.
3. Ouvrir la connexion (jeton d'annulation de la requete lie au delai global).
4. Preparation de session (une seule commande) : `SET SESSION sql_mode = '<mode 8.4 par defaut>', SESSION transaction_read_only = ON` ; si version serveur >= 8.3 : `, SESSION explain_json_format_version = 1`.
5. Commande unique `EXPLAIN FORMAT=JSON ` + texte valide (aucun parametre, pas de `Prepare`). Construite par `MySqlPlanCommand.Build(validatedSql)` qui refuse un texte commencant par `ANALYZE`/`EXPLAIN` et n'est jamais appelee avec autre chose que le texte valide.
6. Lire une seule ligne / une seule colonne texte via `GetTextReader` avec compteur : au-dela de `MaxPlanBytes` (1 Mio) -> abandon, `too-large`. Plus d'une ligne ou d'un jeu de resultats -> `unexpected`.
7. `SHOW WARNINGS` n'est **pas** emis (il renverrait la requete reecrite, potentiellement avec des valeurs).
8. Fermer et disposer la connexion (`Pooling=false` : fermeture physique).
9. `MySqlExplainJsonReader.Read(raw)` -> `PlanSummary` ; JSON invalide -> plan `available` avec `summary = null` et `warning plan-summary-unavailable` (le brut reste fourni).

Jamais emis : `EXPLAIN ANALYZE`, `EXPLAIN FORMAT=TREE` avec `ANALYZE`, la requete metier seule, `SHOW WARNINGS`, `EXPLAIN FOR CONNECTION`.

### Lecture du JSON (format 1)

- `query_block.cost_info.query_cost` -> `totalEstimatedCost` (chaine numerique MySQL convertie en invariant).
- Parcours recursif de `query_block`, `nested_loop[]`, `table`, `ordering_operation`, `grouping_operation`, `duplicates_removal`, `windowing`, `union_result.query_specifications[]`, `materialized_from_subquery`, `attached_subqueries[]`, `optimized_away_subqueries[]` ; operateurs : `query-block`, `nested-loop`, `table-access`, `ordering`, `grouping`, `duplicates-removal`, `windowing`, `union`, `materialized-subquery`, `subquery`.
- `table` : `table_name` (+ schema de la reference resolue si connu), `access_type`, `possible_keys`, `key`, `used_key_parts`, `key_length`, `rows_examined_per_scan`, `rows_produced_per_join`, `filtered`, `cost_info.read_cost/eval_cost/prefix_cost`, `using_index`, `using_temporary_table`, `using_filesort`.
- `attached_condition` et `index_condition` ne sont **pas** reportes dans le resume (ils peuvent contenir des constantes) ; ils restent dans `raw`.
- `message` (ex. `Impossible WHERE`, `No tables used`) -> `messages[]`.
- Avertissements derives (texte fixe) : `full-scan` (`access_type = ALL` et `rows_examined_per_scan` > 1000), `filesort`, `temporary-table`, `no-usable-index` (`possible_keys` absent et `ALL`).
- Plus de 500 noeuds -> `nodesTruncated: true`.

### Erreurs -> `plan.reason`

1142, 1143, 1044 -> `permission-denied` ; 1045 -> `authentication-failed` ; 1042, 2002, 2003, 2005, socket -> `unreachable` ; 1064, 1146, 1054, 1049 -> `rejected-by-server` (message : "Le serveur refuse la requete : catalogue peut-etre obsolete") ; delai de commande / `MySqlException` 3024 / `OperationCanceledException` du delai -> `timeout` ; 2013, 2006 -> `connection-lost` ; version < 8.0 -> `unsupported-server-version`. `providerErrorCode` renseigne, message brut jamais renvoye.

## Limites chiffrees

Connexion 10 s ; commande 15 s ; plan brut 1 Mio ; 500 noeuds ; une connexion par plan ; 4 plans simultanes.

## Frontend

`PlanPanel.vue` : en-tete "Plan estime MySQL - aucune execution" ; cout total libelle "Cout estime (unite MySQL, pas une duree)" ; `PlanTree.vue` en arbre indente (operateur, objet/alias, acces, index utilise, lignes estimees, filtre %, cout) ; champ absent affiche "non fourni", valeur nulle "null" ; avertissements en tete ; brut dans `<details>` avec bouton *Copier* (pas de telechargement automatique).

## Securite

- Aucune execution : seule une commande `EXPLAIN FORMAT=JSON` suit la preparation de session ; `transaction_read_only = ON` en defense supplementaire ; validation prealable (US-29) excluant fonctions utilisateur et fonctions a effet de bord.
- Limite connue : l'optimiseur MySQL peut lire une ligne d'une table `const`/`system` pendant l'optimisation et substituer ses valeurs dans `attached_condition` ; DataDico ne collecte aucune ligne de resultat, n'expose pas ces conditions dans le resume, ne persiste ni ne journalise le brut. Documente dans l'aide de l'ecran.
- Le plan brut n'est jamais journalise ni ecrit sur disque.

## Tests

| Critere | Test |
|---|---|
| CA1 EXPLAIN JSON estime avec acces, index, estimations | Integration `MySqlPlanTests.Returns_estimated_json_plan_with_access_index_and_estimates` (MySQL 8.4 Docker, schema `dd_analysis` avec index ; verifie `format`, `totalEstimatedCost`, `accessType`, `key`, `estimatedRowsPerScan`) ; unitaires `MySqlExplainJsonReaderTests` (fixtures JSON : nested loop, union, sous-requete materialisee, `Impossible WHERE`, champ absent vs `null`, > 500 noeuds, JSON invalide). |
| CA2 ni `EXPLAIN ANALYZE`, ni execution, ni collecte de lignes | Integration `MySqlPlanTests.Only_explain_format_json_is_sent` : journal general (`mysql.general_log`, `log_output=TABLE`) filtre sur l'utilisateur unique du test -> uniquement `Connect`, la preparation de session et `EXPLAIN FORMAT=JSON <requete>` ; aucune ligne contenant `ANALYZE` ni la requete sans prefixe `EXPLAIN`. `MySqlPlanTests.No_rows_examined_or_sent_by_business_query` : `performance_schema.events_statements_history_long` du thread -> une seule instruction `EXPLAIN`, `ROWS_SENT = 1` (la ligne de plan), `ROWS_EXAMINED = 0` sur une requete sans table `const`. `MySqlPlanTests.Side_effect_function_is_never_invoked` : fonction stockee `dd_analysis.touch()` inserant dans `dd_analysis.audit` ; la requete `SELECT dd_analysis.touch()` est `invalid` (`function-not-allowed`) et `audit` reste vide. Unitaire `MySqlPlanCommandTests.Command_is_explain_format_json_prefix_only`. |
| Erreurs | Integration `MySqlPlanTests.User_without_select_gets_permission_denied` (`dd_plan_noperm`) ; `Unknown_table_on_server_is_rejected_by_server` (table presente au catalogue, supprimee sur le serveur) ; unitaires `PlanErrorMapperMySqlTests` (table numero -> raison) ; `MySqlPlanCollectorTests.Plan_over_limit_is_too_large` (lecteur factice). |
| Frontend | Vitest `PlanTree.spec.ts` (absent vs null, libelle cout estime), `PlanPanel.spec.ts`. |

## Hors perimetre

Format `TREE`, plans reels, `SHOW WARNINGS`, recommandations d'index, historique de plans.
