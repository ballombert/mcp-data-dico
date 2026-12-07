# Spec technique - US-34 - Lire les diagnostics et les absences de plan

| Champ | Valeur |
|---|---|
| Story | [US-34](./us.md) |
| Increment | R4 |
| Statut | Prete |
| ADR | 0003, 0007, 0009, 0011 (Proposee), 0012 |
| Architecture commune | [ARCHITECTURE-R4](../ARCHITECTURE-R4.md) |
| Slice code | `src/DataDico/Features/Analysis/AnalyzeSql` |

## Fichiers

- `Features/Analysis/AnalyzeSql/AnalyzeSqlHandler.cs` : version finale (validation, `PlanGate`, collecte, assemblage, mapping des exceptions en raisons).
- `AnalyzeSql/AnalyzeSqlEndpoints.cs` : `POST /api/analysis` (inchange depuis US-29, contrat complet).
- `AnalyzeSql/AnalyzeSqlMcpTool.cs` : `[McpServerToolType]`, methode `[McpServerTool(Name = "analyze_sql_query")]` ; enregistre par l'extension d'enregistrement MCP de R3 (un seul enregistrement pour stdio et HTTP, ADR-0007).
- `Features/Analysis/AnalysisMessages.cs` : messages francais fixes par statut, code de diagnostic et raison de plan.
- `AnalyzeSql/README.md` : resume des stories R4 et exemple d'appel MCP.
- Frontend : `PlanPanel.vue` (etats et raisons), `ValidationPanel.vue`, `analysisLabels.ts` (libelles partages par statut/raison).
- Doc : section "Analyse SQL" de `README.md` racine / guide MCP (exemple `analyze_sql_query`), ecrite par le developpeur.

## Contrats

REST : `AnalysisResult` d'[ARCHITECTURE-R4](../ARCHITECTURE-R4.md#contrat-analysisresult-rest-et-mcp).

Outil MCP `analyze_sql_query` :

| Argument | Type | Regle |
|---|---|---|
| `datasource` | string, requis | identifiant renvoye par `list_datasources` (R3) |
| `sql` | string, requis | 1..65 536 octets UTF-8 |
| `includePlan` | boolean, defaut `false` | demande explicite de plan (US-31) |
| `includeRawPlan` | boolean, defaut `false` | inclut `plan.raw` (borne 1 Mio) ; sinon `raw` omis et `rawBytes` renseigne |

Resultat : `structuredContent` = `AnalysisResult` (meme serialisation que REST, `JsonSerializerOptions` partagees) ; `content[0]` texte court : `Validation : <statut> (<n> diagnostics). Plan : <etat/raison>.` ; `isError = false` pour toute analyse menee a terme, meme `invalid`.

Erreurs d'outil (`isError = true`, `structuredContent = { code, message, correlationId }`) : `datasource-not-found`, `sql-required`, `sql-too-long`, `unexpected`. Memes codes que les `ProblemDetails` REST equivalents (`source-not-found` REST <-> `datasource-not-found` MCP, table de correspondance dans `AnalysisMessages`).

## Regles / Algorithme

1. Charger la source (REST : `sourceId` ; MCP : identifiant `list_datasources`). Introuvable -> 404 / erreur d'outil.
2. `ISqlValidator.ValidateAsync` -> `validation` (toujours present dans la reponse).
3. `PlanGate.Decide` -> raison immediate ou autorisation.
4. Collecte : toute exception est convertie en `plan.state = absent` + `reason` + `providerErrorCode` ; **la validation obtenue n'est jamais modifiee ni retiree** par un echec de plan (EF-13). `OperationCanceledException` venant de la requete client -> `cancelled` (reponse non lue par le client mais journal coherent).
5. Coherence des statuts : un seul `AnalyzeSqlHandler` produit le resultat pour REST et MCP ; les deux surfaces serialisent le meme objet. Libelles Vue derives des memes codes.
6. Non-invention :
   - `plan.summary` ne contient que des champs lus dans la sortie moteur (`PlanField<T>` : absent = omis, nul = `null`) ;
   - aucune propriete de duree (`duration`, `elapsed`, `executionTime`, `ms`) n'existe dans les contrats ; `estimatedCost` est toujours accompagne de `costUnit` et `isEstimate: true` ;
   - si le resume ne peut etre construit, `summary = null` + avertissement, jamais un resume partiel presente comme complet (`nodesTruncated` quand tronque).
7. Journalisation : `analysis.completed` avec `correlationId`, moteur, statut de validation, etat/raison du plan, durees internes (temps de traitement DataDico, pas temps de requete) ; jamais le texte SQL, le plan ou un secret.

### Matrice des causes (CA1)

| Situation | `validation.status` | `plan.state` / `reason` |
|---|---|---|
| droits insuffisants | `valid` | `absent` / `permission-denied` |
| delai depasse | `valid` | `absent` / `timeout` |
| deconnexion pendant la collecte | `valid` | `absent` / `connection-lost` |
| plan trop volumineux | `valid` | `absent` / `too-large` |
| serveur injoignable | `valid` | `absent` / `unreachable` |
| requete refusee par le serveur | `valid` | `absent` / `rejected-by-server` (+ avertissement : catalogue peut-etre obsolete) |

## Limites chiffrees

Celles d'ARCHITECTURE-R4 ; reponse MCP sans `raw` : environ 50 Kio max (500 noeuds, 200 diagnostics) ; avec `raw` : + 1 Mio.

## Frontend

- `AnalysisView.vue` affiche toujours deux panneaux distincts : "Validation" puis "Plan estime". Un echec de plan n'efface ni ne grise le panneau de validation.
- `PlanPanel.vue` : `absent` -> icone information (pas d'erreur rouge), libelle de la raison, `providerErrorCode` si present, `correlationId` copiable ; `available` -> US-32/US-33.
- Aucun libelle "duree", "temps" ou "ms" ; le cout porte la mention "estime, unite du moteur".
- `analysisLabels.ts` couvre tous les codes de statut, diagnostic et raison (test d'exhaustivite contre la liste exportee par l'API dans un fichier `analysis-codes.json` genere au build des tests).

## Securite

- MCP : memes garanties que REST (aucun secret, aucune connexion de plan sans `includePlan: true`, source activee requise) ; outil expose en HTTP derriere `LocalRequestGuard` (ADR-0009) et en stdio.
- `raw` absent par defaut en MCP pour limiter la diffusion de constantes de requete et la saturation de contexte.
- Les messages d'erreur ne contiennent ni chaine de connexion, ni message brut pilote (ADR-0008).

## Tests

| Critere | Test |
|---|---|
| CA1 validation conservee, cause propre du plan (droits, delai, deconnexion, volume) | `AnalyzeSqlTests.Plan_failure_keeps_validation_and_reports_reason` (theorie, `FakePlanCollector` levant successivement `permission-denied`, `timeout`, `connection-lost`, `too-large`, `unreachable`, `rejected-by-server` : `validation.status = valid` et diagnostics identiques a une analyse sans plan ; `plan.reason` attendu) ; integration `MySqlPlanTests.Too_small_plan_limit_gives_too_large` et `SqlServerPlanTests.Too_small_plan_limit_gives_too_large` (`MaxPlanBytes = 100`), `*PlanTests.User_without_select_gets_permission_denied` (US-32/33) ; Vitest `AnalysisView.spec.ts` "plan absent n'efface pas la validation". |
| CA2 statuts coherents Vue/API/MCP | `AnalyzeSqlMcpToolTests.Mcp_result_equals_rest_result` (meme catalogue, memes entrees : `validation` et `plan` identiques hors `correlationId`) ; `AnalyzeSqlMcpTransportTests.Stdio_and_http_return_equivalent_results` (harnais R3 : client stdio sur processus `mcp stdio` et client Streamable HTTP sur `serve`, meme repertoire de donnees ; cas `valid`, `invalid`, `indeterminate`, `datasource-not-found`) ; Vitest `analysisLabels.spec.ts` (exhaustivite des codes). |
| CA2 cout estime jamais presente comme duree | `AnalysisContractTests.No_duration_property_in_contract` (reflexion sur `AnalysisResult` et `PlanSummary` + JSON serialise : aucune cle dont un segment camelCase vaut `duration`, `elapsed`, `time` ou `ms`) ; `AnalysisContractTests.Cost_always_has_unit_and_is_estimate` ; Vitest `PlanPanel.spec.ts` (texte "estime", absence de "ms"/"duree"). |
| CA2 informations absentes non inventees | `PlanFieldTests.Absent_is_omitted_null_is_serialized_null` ; `MySqlExplainJsonReaderTests.Missing_fields_are_not_invented`, `ShowplanXmlReaderTests.Missing_attributes_are_not_invented` ; `AnalyzeSqlTests.Unreadable_plan_gives_null_summary_with_warning`. |
| Erreurs MCP | `AnalyzeSqlMcpToolTests.Unknown_datasource_is_structured_tool_error`, `Sql_too_long_is_structured_tool_error`, `Raw_plan_omitted_unless_requested`, `Include_plan_false_opens_no_connection`. |
| Confidentialite | `AnalyzeSqlLoggingTests.Sql_and_plan_are_never_logged` (sentinelle dans la requete et dans le plan factice) ; `SecretLeakTests` etendu a l'analyse (secret sentinelle, plan en echec d'authentification). |

## Hors perimetre

Historique et comparaison de plans, export de resultats d'analyse, explication en langage naturel du plan, outils MCP d'administration des plans.
