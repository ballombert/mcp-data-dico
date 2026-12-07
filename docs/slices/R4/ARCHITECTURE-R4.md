# Architecture technique commune - R4 Analyse SQL

Statut : Prete. ADR appliques : 0003, 0004, 0006, 0007, 0008, 0009, 0011 (Proposee), 0012, 0013, 0017 (Proposee). Complete [ARCHITECTURE-R1](../R1/ARCHITECTURE-R1.md) ; les specs R4 referencent ce document au lieu de le repeter.

**Prerequis bloquant** : ADR-0011 et ADR-0017 doivent passer `Acceptee` (decision utilisateur) avant que l'orchestrateur passe une story R4 en `En developpement`. Les specs R4 ne contredisent aucun ADR accepte.

## Vue d'ensemble

```text
Vue AnalysisView / POST /api/analysis / outil MCP analyze_sql_query
        |
        v
Features/Analysis/AnalyzeSql (AnalyzeSqlHandler)
   1. charge la source (SQLite)                              -> 404 sinon
   2. ISqlValidator.ValidateAsync(source, sql)               -> ValidationResult (aucun acces reseau)
   3. PlanGate.Decide(request, source, validation)           -> PlanDecision (aucun acces reseau)
   4. si autorise : IPlanCollector[engine].CollectAsync(...) -> PlanResult (connexion dediee)
   5. AnalysisResult { validation, plan }                    (rien n'est persiste ni journalise)
```

- Une analyse est **sans etat** : ni le texte SQL, ni le resultat, ni le plan ne sont ecrits dans SQLite, sur disque ou dans les journaux (EF-14).
- La validation ne se connecte jamais a la source. Seule l'etape 4 ouvre une connexion, et seulement si toutes les conditions de [US-31](./US-31-autoriser-plans/spec-technique.md) sont reunies.
- Les services de validation et de collecte sont exposes par leurs slices sous forme d'interfaces enregistrees en DI ; `AnalyzeSql` ne reference aucun handler d'une autre slice (ADR-0003).

## Arborescence

```text
src/DataDico/Features/Analysis/
  AnalysisContracts.cs                 AnalysisRequest, AnalysisResult, ValidationResult, PlanResult, Diagnostic, enums (partage du domaine Analysis)
  AnalysisOptions.cs                   options DataDico:Analysis (limites ci-dessous)
  AnalysisServiceCollectionExtensions.cs
  ValidateSql/                         US-29, US-30
    ISqlValidator.cs, SqlValidator.cs
    QueryModel/                        modele neutre : QueryBlock, FromItem, ColumnRef, SelectItem...
    Resolution/                        CatalogLookup, ReferenceResolver, CatalogEvidence
    Policy/                            StatementPolicy, FunctionAllowList.TSql.cs, FunctionAllowList.MySql.cs
    TSql/                              TSqlDialectAnalyzer (ScriptDom TSql160Parser), TSqlQueryModelBuilder (TSqlFragmentVisitor)
    MySql/                             MySqlDialectAnalyzer, MySqlQueryModelBuilder, Grammar/ (code ANTLR genere, ADR-0017)
    README.md
  PlanSettings/                        US-31
    PlanSettingsEndpoints.cs, PlanGate.cs, README.md
  EstimatedPlan/                       US-32, US-33
    IPlanCollector.cs, PlanCollectorRegistry.cs, PlanConcurrencyLimiter.cs, PlanField.cs
    MySql/MySqlPlanCollector.cs, MySqlExplainJsonReader.cs
    SqlServer/SqlServerPlanCollector.cs, ShowplanXmlReader.cs
    README.md
  AnalyzeSql/                          US-29 (point d'entree minimal), US-34 (resultat complet + MCP)
    AnalyzeSqlEndpoints.cs, AnalyzeSqlHandler.cs, AnalyzeSqlMcpTool.cs, README.md
src/DataDico.Web/src/features/analysis/
  AnalysisView.vue, ValidationPanel.vue, DiagnosticList.vue, PlanPanel.vue, PlanTree.vue, analysisApi.ts, analysisLabels.ts
tests/DataDico.Tests/Features/Analysis/          unitaires + API (+ Corpus/mysql, Corpus/tsql)
tests/DataDico.IntegrationTests/Analysis/        plans sur moteurs reels (Docker)
```

Packages ajoutes a `DataDico.csproj` : `Microsoft.SqlServer.TransactSql.ScriptDom` (180.x, MIT), `Antlr4.Runtime.Standard` 4.13.1 (BSD-3). `THIRD-PARTY-NOTICES.md` mis a jour.

## Sequencement des stories

| Story | Livre |
|---|---|
| US-29 | Validateur (deux dialectes, politique, allow-list, resolution), `POST /api/analysis` et ecran Vue en mode validation seule (`plan.reason = not-requested` ou `disabled`). |
| US-30 | Statuts `unsupported` / `indeterminate`, preuves de catalogue (migration `AnalysisCatalogScope`), limites d'analyse. |
| US-31 | Migration `SourcePlansEnabled`, `PUT /api/sources/{id}/plan-settings`, `PlanGate`, case "Demander le plan" ; collecteur factice en tests. |
| US-32 | `MySqlPlanCollector` + lecture `EXPLAIN FORMAT=JSON`. |
| US-33 | `SqlServerPlanCollector` + lecture SHOWPLAN XML. |
| US-34 | Raisons d'absence completes, coherence API / Vue / MCP, outil MCP `analyze_sql_query` (stdio et HTTP). |

## Contrat `AnalysisResult` (REST et MCP)

```json
{
  "correlationId": "7c1d...",
  "source": { "id": "...", "key": "3f6c...", "displayName": "CRM", "engine": "mysql" },
  "dialect": { "engine": "mysql", "parser": "antlr-mysql-oracle", "serverVersion": "8.4.3" },
  "validation": {
    "status": "valid",
    "message": "Requete valide dans le perimetre controle.",
    "statementKind": "select",
    "diagnostics": [
      { "severity": "warning", "code": "catalog-stale", "message": "Catalogue importe il y a plus de 30 jours.",
        "line": null, "column": null, "length": null, "reference": null }
    ],
    "diagnosticsTruncated": false,
    "references": [
      { "kind": "object", "schema": "dd_sales", "name": "orders", "objectKind": "table", "objectId": "...", "aliases": ["o"], "resolution": "resolved" },
      { "kind": "cte", "name": "recent", "resolution": "resolved" }
    ],
    "evidence": { "lastImportedAt": "2026-11-02T10:00:00Z", "schemas": [{ "schema": "dd_sales", "complete": true, "importedAt": "..." }], "stale": true },
    "scopeNote": "La validation hors ligne ne garantit ni les permissions, ni la performance, ni l'innocuite des fonctions cote serveur."
  },
  "plan": {
    "requested": true,
    "state": "available",
    "reason": null,
    "message": "Plan estime obtenu (aucune execution).",
    "format": "mysql-explain-json",
    "isEstimate": true,
    "costUnit": "mysql-cost-unit",
    "collectedAt": "2026-12-07T21:00:00Z",
    "summary": { "totalEstimatedCost": 12.45, "nodes": [], "warnings": [], "nodesTruncated": false },
    "raw": "{ \"query_block\": ... }",
    "rawBytes": 2048,
    "providerErrorCode": null
  }
}
```

- `validation.status` : `valid` | `invalid` | `unsupported` | `indeterminate` (EF-12). Priorite : au moins un diagnostic `error` -> `invalid` ; sinon au moins un `unsupported` -> `unsupported` ; sinon au moins un `indeterminate` -> `indeterminate` ; sinon `valid`. `valid` n'est jamais renvoye si l'analyse n'a pas parcouru toute la requete.
- `diagnostics[].severity` : `error` | `unsupported` | `indeterminate` | `warning` | `info`. `line`/`column` 1-based (positions dans le texte soumis), `null` si non localisable.
- `plan.state` : `available` | `absent`. `plan.reason` (si `absent`) : voir tableau ci-dessous. Champs `format`, `summary`, `raw`, `costUnit`, `collectedAt` presents seulement si `available`.
- Distinction absent / nul (EF-13) dans `summary.nodes[]` : une propriete que le moteur ne fournit pas est **omise** ; une propriete que le moteur fournit avec une valeur nulle est serialisee `null`. Implementation : `PlanField<T>` (`IsPresent`, `Value`) avec convertisseur JSON et `JsonIgnoreCondition.WhenWritingDefault`.
- Aucun champ de duree mesuree (`duration`, `elapsed`, `ms`, `time`) n'existe dans le contrat ; les couts sont `estimatedCost` avec `costUnit` (EF-13, US-34).
- Enums en chaine kebab-case ; messages francais fixes par code (table `AnalysisMessages`), jamais de message brut du pilote.

## Raisons d'absence de plan (`plan.reason`)

| Code | Cause | Connexion ouverte ? |
|---|---|---|
| `not-requested` | `requestPlan`/`includePlan` absent ou faux | non |
| `disabled` | `Sources.PlansEnabled = false` | non |
| `not-eligible` | statut de validation different de `valid` | non |
| `not-configured` | source sans hote/utilisateur/secretRef (hors ligne) | non |
| `secret-missing` | secret non resolu (ADR-0008) | non |
| `busy` | limite de plans simultanes atteinte apres attente | non |
| `unreachable` | serveur injoignable | tentative |
| `authentication-failed` | authentification refusee | tentative |
| `permission-denied` | droits insuffisants (MySQL 1142/1143/1044 ; SQL Server 262, 229, 230) | oui |
| `rejected-by-server` | le moteur refuse la requete (syntaxe/objet inconnu : MySQL 1064/1146/1054 ; SQL Server 102/156/207/208) ; signale un ecart catalogue/serveur | oui |
| `timeout` | delai de plan depasse | oui |
| `connection-lost` | connexion coupee pendant la collecte | oui |
| `too-large` | plan brut > `MaxPlanBytes` | oui |
| `unsupported-server-version` | version serveur hors support | oui |
| `cancelled` | requete HTTP/MCP annulee | oui |
| `unexpected` | autre erreur (journal : type d'exception + correlationId) | oui |

## Donnees SQLite (migrations R4)

| Migration | Story | Changement |
|---|---|---|
| `AnalysisCatalogScope` | US-30 | Table `SourceImportedSchemas` (Id, SourceId FK cascade, Schema, Complete bool, ImportedAt ; unique (SourceId, Schema) BINARY). Colonne `Sources.ServerVersion` (texte, null). Ecrits par l'application d'un import d'instantane technique (service d'application d'import : `Features/Import/ApplyImport` en R1, `Shared/Sync/` apres ADR-0015) pour chaque schema de `scope.schemas` avec `scope.complete` et `source.serverVersion`. Un dictionnaire enrichi ne les modifie pas. |
| `SourcePlansEnabled` | US-31 | Colonne `Sources.PlansEnabled` (bool, non null, defaut `false` ; lignes existantes `false`) et `Sources.PlansEnabledAt` (date, null). |

`PlansEnabled`, `PlansEnabledAt` et `ServerVersion` sont de la configuration locale : exclus des exports JSON et des reponses MCP (ADR-0008). Un import ne les modifie jamais, sauf `ServerVersion` (issu de l'instantane technique).

## Limites (options `DataDico:Analysis`, verifiees aux bornes)

| Limite | Defaut | Effet au-dela |
|---|---|---|
| Taille du texte SQL | 65 536 octets UTF-8 | `400 sql-too-long` (REST) / erreur d'outil `sql-too-long` (MCP) |
| Jetons lexicaux | 20 000 | `indeterminate` `analysis-limit-reached` |
| Profondeur d'imbrication (sous-requetes + CTE + tables derivees) | 32 | `indeterminate` `analysis-limit-reached` |
| References d'objets distinctes | 100 | `indeterminate` `analysis-limit-reached` |
| Budget de temps de validation (parse + resolution) | 2 s | `indeterminate` `analysis-limit-reached` |
| Diagnostics renvoyes | 200 | `diagnosticsTruncated: true` |
| Delai de connexion pour plan | 10 s | `plan.reason = unreachable` / `timeout` |
| Delai de commande de plan | 15 s (`PlanCommandTimeoutSeconds`) | `timeout` |
| Taille du plan brut | 1 048 576 octets (`MaxPlanBytes`) | `too-large`, aucun plan partiel |
| Noeuds de resume de plan | 500 | `nodesTruncated: true` |
| Plans simultanes (processus) | 4, attente max 5 s | `busy` |
| Anciennete du catalogue avant `catalog-stale` | 30 jours (`CatalogStaleAfterDays`, 0 = desactive) | avertissement ; `indeterminate` si une reference est introuvable |

## API R4

| Methode | Route | Slice |
|---|---|---|
| POST | `/api/analysis` | Analysis/AnalyzeSql |
| PUT | `/api/sources/{id}/plan-settings` | Analysis/PlanSettings |
| GET | `/api/sources`, `/api/sources/{id}` (champ `plansEnabled` ajoute) | Sources/DeclareSource |

`POST /api/analysis` est une methode non sure : en-tete `X-DataDico-Request: 1` obligatoire (ADR-0009).

## Outil MCP

`analyze_sql_query` (slice `AnalyzeSql`, `[McpServerToolType]`, enregistre une fois pour stdio et Streamable HTTP, ADR-0007) : arguments `datasource` (identifiant renvoye par `list_datasources`), `sql`, `includePlan` (bool, defaut false), `includeRawPlan` (bool, defaut false). Resultat : `AnalysisResult` en `structuredContent` (+ resume texte), `raw` omis sauf `includeRawPlan`. Aucun outil MCP ne permet de modifier `PlansEnabled`.

## Frontend

`features/analysis/AnalysisView.vue` (route `/analysis`, entree de navigation "Analyse SQL") ; reglage des plans dans `features/sources/PlanSettingsToggle.vue`. Libelles : "Cout estime (unite du moteur, pas une duree)". Aucune donnee d'analyse n'est stockee dans `localStorage`.

## Strategie de test

- Unitaires (`tests/DataDico.Tests/Features/Analysis/`) : corpus de requetes par dialecte (`Corpus/tsql/*.sql`, `Corpus/mysql/*.sql`, en-tete `-- expect: <status> <code>`), execute par une theorie `CorpusTests` ; catalogue SQLite de test `AnalysisCatalogBuilder`.
- API : `DataDicoFactory` avec `FakePlanCollector` (compte les ouvertures de connexion, peut lever chaque categorie d'erreur).
- Integration Docker (`docker compose run --rm tests`, ADR-0013) : fixtures `MySqlFixture` / `SqlServerFixture` etendues par `AnalysisDatabase` : schema `dd_analysis`, comptes `dd_plan_ok` (droits requis), `dd_plan_noperm` (MySQL : sans `SELECT` ; SQL Server : `SELECT` sans `SHOWPLAN`), activation du journal general MySQL (`log_output=TABLE`) et du consommateur `events_statements_history_long`, session Extended Events SQL Server `dd_plan_audit` filtree sur `client_app_name = 'DataDico-plan'`.
- Vitest : composants `ValidationPanel`, `PlanPanel`, `PlanTree`.
