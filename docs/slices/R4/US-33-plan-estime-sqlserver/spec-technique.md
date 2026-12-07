# Spec technique - US-33 - Lire un plan estime SQL Server

| Champ | Valeur |
|---|---|
| Story | [US-33](./us.md) |
| Increment | R4 |
| Statut | Prete |
| ADR | 0006, 0008, 0011 (Proposee), 0013 |
| Architecture commune | [ARCHITECTURE-R4](../ARCHITECTURE-R4.md) |
| Slice code | `src/DataDico/Features/Analysis/EstimatedPlan` |

## Fichiers

- `Features/Analysis/EstimatedPlan/SqlServer/SqlServerPlanCollector.cs` (`IPlanCollector`, `Engine = "sqlserver"`).
- `EstimatedPlan/SqlServer/ShowplanXmlReader.cs` : XML Showplan -> `PlanSummary`.
- `EstimatedPlan/PlanErrorMapper.SqlServer.cs`.
- Reutilise `PlanField.cs`, `PlanSummary.cs`, `PlanConcurrencyLimiter.cs` (US-32) et la construction `SqlConnectionStringBuilder` de `Shared/Introspection/SqlServer` (R1).
- Frontend : `PlanPanel.vue`, `PlanTree.vue` (colonnes specifiques SQL Server).
- Integration : `tests/DataDico.IntegrationTests/Analysis/SqlServerPlanTests.cs`, `sql/mssql-analysis.sql`.

## Contrats

`plan` disponible : `format = "sqlserver-showplan-xml"`, `costUnit = "sqlserver-estimated-subtree-cost"`, `raw` = XML Showplan brut (chaine), `summary` :

```json
{ "totalEstimatedCost": 0.0065704, "estimatedRows": 12.0, "optimizationLevel": "FULL",
  "earlyAbortReason": null, "cardinalityEstimationModel": 160, "degreeOfParallelism": null,
  "nodes": [
    { "id": 0, "parentId": null, "operator": "Nested Loops", "logicalOperator": "Inner Join",
      "estimatedRows": 12.0, "estimatedCost": 0.0065704, "estimatedIo": 0.0, "estimatedCpu": 0.00005, "parallel": false },
    { "id": 1, "parentId": 0, "operator": "Index Seek", "logicalOperator": "Index Seek",
      "object": "dd_analysis.orders", "alias": "o", "index": "ix_orders_date", "seek": true,
      "estimatedRows": 12.0, "estimatedCost": 0.0032831 }
  ],
  "missingIndexes": [ { "impact": 87.5, "object": "dd_analysis.order_line", "equality": ["order_id"], "inequality": [], "include": ["qty"] } ],
  "warnings": [ { "code": "no-join-predicate", "message": "Jointure sans predicat." } ],
  "nodesTruncated": false }
```

## Regles / Algorithme

### Collecte (connexion dediee, jamais remise en pool)

1. Prerequis : `PlanGate` a autorise (US-31) ; texte valide (une instruction `SELECT`, sans `;` final ni `GO`).
2. `SqlConnectionStringBuilder` : parametres de la source + secret ; **`Pooling = false`**, `ApplicationName = "DataDico-plan"`, `ConnectTimeout = 10`, `MultipleActiveResultSets = false`, `PersistSecurityInfo = false`, `Encrypt`/`TrustServerCertificate` de la source. Le nom d'application distinct garantit en plus un pool different de celui de l'introspection.
3. `await using var connection` ; `OpenAsync(ct)`.
4. Lot 1 (seul dans son lot) : `SET SHOWPLAN_XML ON` (`ExecuteNonQueryAsync`).
5. Lot 2 : texte valide, `CommandType.Text`, **sans parametre** (evite `sp_executesql`), `CommandTimeout = 15`, `ExecuteReaderAsync(CommandBehavior.SequentialAccess)` ; attendu : un seul jeu de resultats, une ligne, une colonne XML ; lecture par `GetTextReader(0)` avec compteur `MaxPlanBytes` (1 Mio) -> sinon `too-large`. Tout autre jeu de resultats -> `unexpected` (et rien n'est renvoye).
6. Aucun `SET SHOWPLAN_XML OFF` n'est requis : bloc `finally` -> `connection.Dispose()` ; avec `Pooling=false` la session est fermee physiquement (logout), y compris apres exception ou annulation. Aucune autre operation ne peut recevoir une session en mode SHOWPLAN.
7. `ShowplanXmlReader.Read(raw)` : `XmlReaderSettings { DtdProcessing = Prohibit, XmlResolver = null, MaxCharactersInDocument = 2 * MaxPlanBytes }` ; espace de noms `http://schemas.microsoft.com/sqlserver/2004/07/showplan`.

Jamais emis : `SET STATISTICS XML ON`, `SET STATISTICS PROFILE ON`, `SET SHOWPLAN_ALL/TEXT`, execution de la requete sans SHOWPLAN actif.

### Lecture du XML

- `StmtSimple` : `@StatementSubTreeCost` -> `totalEstimatedCost`, `@StatementEstRows`, `@StatementOptmLevel`, `@StatementOptmEarlyAbortReason`, `@CardinalityEstimationModelVersion` ; `QueryPlan@DegreeOfParallelism`.
- `RelOp` recursif : `@NodeId`, `@PhysicalOp`, `@LogicalOp`, `@EstimateRows`, `@EstimatedTotalSubtreeCost`, `@EstimateIO`, `@EstimateCPU`, `@Parallel` ; `Object` (`@Schema`, `@Table`, `@Index`, `@Alias`, crochets retires) ; presence de `SeekPredicates` -> `seek: true`.
- `MissingIndexes/MissingIndexGroup` -> `missingIndexes` (impact, colonnes EQUALITY/INEQUALITY/INCLUDE).
- `Warnings` : `NoJoinPredicate` -> `no-join-predicate`, `ColumnsWithNoStatistics` -> `columns-without-statistics`, `PlanAffectingConvert` -> `plan-affecting-convert`, `UnmatchedIndexes` -> `unmatched-indexes` ; autres elements -> `other:<NomElement>`.
- `ParameterList`, `ScalarOperator@ScalarString` et predicats ne sont **pas** reportes dans le resume (ils restent dans `raw`).
- Attribut absent -> champ omis ; aucun champ invente (ex. pas de `estimatedRows` si `@EstimateRows` absent).
- XML illisible -> plan `available`, `summary = null`, avertissement `plan-summary-unavailable`.

### Erreurs -> `plan.reason`

262 (SHOWPLAN refuse), 229, 230 -> `permission-denied` ; 18456 -> `authentication-failed` ; 4060 (base indisponible) -> `rejected-by-server` ; 2, 53, 40, 10060, 10061, 11001, socket -> `unreachable` ; 102, 156, 207, 208, 4104 -> `rejected-by-server` ; -2 / delai -> `timeout` ; `SqlException` de classe >= 20, `IOException`, 10054, 233 -> `connection-lost` ; version < 14 (2017) -> `unsupported-server-version`. `providerErrorCode` renseigne ; message brut jamais renvoye ; dans tous les cas la connexion est disposee avant de rendre le resultat.

## Limites chiffrees

Connexion 10 s ; commande 15 s ; XML brut 1 Mio ; 500 noeuds ; une connexion physique par plan ; 4 plans simultanes.

## Frontend

`PlanPanel.vue` : en-tete "Plan estime SQL Server - aucune execution" ; "Cout de sous-arbre estime (unite SQL Server, pas une duree)" ; `PlanTree.vue` : operateur physique / logique, objet.index, seek/scan, lignes estimees, cout ; section "Index manquants suggeres par le moteur" (libelle : suggestion du moteur, non verifiee) ; brut XML dans `<details>`.

## Securite

- SHOWPLAN compile sans executer ; permissions requises : `SHOWPLAN` sur la base **et** `SELECT` sur les objets (exigence SQL Server : un compte sans `SELECT` ne peut pas obtenir le plan, donc l'absence d'execution est prouvee autrement, voir tests).
- Connexion non poolee, jetee meme en cas d'erreur ou d'annulation : aucun etat SHOWPLAN ne fuit vers l'introspection ni vers une autre analyse.
- Plan brut non journalise, non persiste.

## Tests

| Critere | Test |
|---|---|
| CA1 XML estime + lecture, sans execution metier | Integration `SqlServerPlanTests.Returns_estimated_xml_plan_with_operators_and_indexes` (SQL Server 2022 Docker, schema `dd_analysis`, index et cle etrangere : verifie `format`, `totalEstimatedCost`, un `Index Seek` sur `ix_orders_date`). `SqlServerPlanTests.Runtime_error_query_returns_plan_without_error` : `SELECT CONVERT(int, label) FROM dd_analysis.labels` ou `label` contient `'abc'` -> plan `available`, aucune erreur 245 (l'execution aurait echoue). `SqlServerPlanTests.Only_showplan_batches_are_sent` : session Extended Events `dd_plan_audit` (`sql_batch_starting`, `rpc_starting`, filtre `client_app_name = 'DataDico-plan'`) -> exactement `SET SHOWPLAN_XML ON` puis le texte de la requete, aucun `rpc` (`sp_executesql`) ni `SET STATISTICS`. Unitaires `ShowplanXmlReaderTests` (fixtures : nested loops, missing index, warnings, attribut absent, > 500 noeuds, DTD refusee). |
| CA2 erreur pendant la collecte : aucun etat SHOWPLAN reutilise, erreur explicite | Integration `SqlServerPlanTests.Failed_plan_closes_session_and_no_showplan_leaks` : requete rejetee par le serveur (table supprimee cote serveur) -> `plan.reason = rejected-by-server` ; puis `sys.dm_exec_sessions` (compte admin) ne contient plus de session `program_name = 'DataDico-plan'` ; puis une extraction/test de connexion de la meme source via l'introspecteur R1 renvoie des lignes normales (pas de XML de plan). `SqlServerPlanTests.Cancelled_plan_disposes_connection` (annulation apres `SET SHOWPLAN_XML ON` via jeton, meme verification). `SqlServerPlanTests.User_without_showplan_gets_permission_denied` (`dd_plan_noperm` : `SELECT` sans `SHOWPLAN` -> 262). Unitaires `SqlServerPlanCollectorTests.Connection_string_disables_pooling` (builder inspecte), `PlanErrorMapperSqlServerTests`. |
| Frontend | Vitest `PlanTree.spec.ts` (variante SQL Server, index manquants libelles comme suggestions). |

## Hors perimetre

Plans reels (`STATISTICS XML`), Query Store, plan en cache, rendu graphique type SSMS, recommandations d'index au-dela de celles du moteur.
