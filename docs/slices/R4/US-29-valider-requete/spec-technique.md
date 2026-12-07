# Spec technique - US-29 - Valider une requete dans son dialecte

| Champ | Valeur |
|---|---|
| Story | [US-29](./us.md) |
| Increment | R4 |
| Statut | Prete |
| ADR | 0003, 0004, 0009, 0011 (Proposee), 0017 (Proposee) |
| Architecture commune | [ARCHITECTURE-R4](../ARCHITECTURE-R4.md) |
| Slice code | `src/DataDico/Features/Analysis/ValidateSql` (+ point d'entree `Features/Analysis/AnalyzeSql`) |

## Fichiers

- `Features/Analysis/AnalysisContracts.cs`, `AnalysisOptions.cs`, `AnalysisServiceCollectionExtensions.cs` (partages du domaine Analysis).
- `Features/Analysis/ValidateSql/ISqlValidator.cs` : `Task<ValidationResult> ValidateAsync(SourceEntity source, string sql, CancellationToken ct)`.
- `ValidateSql/SqlValidator.cs` : enchaine pre-controles, analyse dialectale, politique, resolution, calcul du statut.
- `ValidateSql/TSql/TSqlDialectAnalyzer.cs` : `TSql160Parser(initialQuotedIdentifiers: true)` ; `TSqlQueryModelBuilder.cs` (`TSqlFragmentVisitor`).
- `ValidateSql/MySql/MySqlDialectAnalyzer.cs`, `MySqlQueryModelBuilder.cs` (visitor ANTLR), `Grammar/` (code genere, ADR-0017), `scripts/generate-mysql-parser.sh`.
- `ValidateSql/QueryModel/*.cs` : `QueryBlock`, `CteDefinition`, `FromItem` (`TableRef`, `DerivedTable`, `CteRef`, `Join`), `SelectItem` (`Star`, `ExpressionItem`), `ColumnRef`, `FunctionCall`, `SetOperation`, `SourceSpan`.
- `ValidateSql/Policy/StatementPolicy.cs`, `FunctionAllowList.TSql.cs`, `FunctionAllowList.MySql.cs`.
- `ValidateSql/Resolution/CatalogLookup.cs` (une requete SQLite par analyse), `ReferenceResolver.cs`.
- `Features/Analysis/AnalyzeSql/AnalyzeSqlEndpoints.cs`, `AnalyzeSqlHandler.cs` (version minimale : validation + `plan` absent `not-requested`/`disabled`, completee par US-31..34).
- Frontend : `features/analysis/AnalysisView.vue`, `ValidationPanel.vue`, `DiagnosticList.vue`, `analysisApi.ts`, `analysisLabels.ts` ; entree "Analyse SQL" dans `App.vue` et `router.ts`.

## Contrats

`POST /api/analysis` :

```json
{ "sourceId": "...", "sql": "WITH r AS (SELECT id FROM dd_sales.orders) SELECT o.id FROM r JOIN dd_sales.orders o ON o.id = r.id", "requestPlan": false }
```

| Reponse | Cas |
|---|---|
| 200 `AnalysisResult` | toute analyse menee a terme, quel que soit `validation.status` |
| 400 `validation-failed` | `sourceId` absent, `sql` absent/vide apres trim (`errors[].code = sql-required`), `sql` > 65 536 octets (`sql-too-long`), champ inconnu |
| 404 `source-not-found` | source inconnue |

Le statut HTTP ne depend pas du statut de validation : une requete `invalid` est un resultat 200.

## Regles / Algorithme

### 1. Pre-controles (texte brut)

- Normalisation : fins de ligne conservees (positions), BOM retire.
- MySQL : commentaire executable `/*!` -> `error executable-comment-forbidden` (ADR-0017), analyse arretee.
- Un seul `;` final (suivi seulement d'espaces/commentaires) est tolere et retire du texte transmis au plan ; tout autre `;` est traite par le parseur.

### 2. Analyse syntaxique

- T-SQL : `TSql160Parser.Parse(reader, out errors)` ; chaque `ParseError` -> `error syntax-error` (ligne, colonne, message ScriptDom reformule en francais : "Erreur de syntaxe pres de '<jeton>'").
- MySQL : grammaire Oracle (version serveur = `Sources.ServerVersion` sinon 8.4.0, `sql_mode` 8.4 par defaut) ; erreurs du lexer/parser -> `error syntax-error`.
- Toute erreur de syntaxe -> statut `invalid`, pas de resolution.

### 3. Politique d'instruction (EF-12)

| Regle | Code (`error`) |
|---|---|
| 0 instruction | `empty-statement` |
| > 1 instruction (batch T-SQL ou plusieurs instructions MySQL, `GO` compris) | `multiple-statements` |
| `INSERT`, `UPDATE`, `DELETE`, `MERGE`, `REPLACE`, `TRUNCATE`, `LOAD DATA`, `IMPORT TABLE` | `write-forbidden` |
| `CREATE`, `ALTER`, `DROP`, `RENAME`, `GRANT`, `REVOKE`, `ANALYZE TABLE`, `OPTIMIZE`, `REPAIR` | `ddl-forbidden` |
| `EXEC`/`EXECUTE`, `sp_executesql`, `CALL`, `PREPARE`/`EXECUTE` MySQL, `DO` | `procedure-forbidden` |
| `SET`, `USE`, `DECLARE`, `BEGIN`/`COMMIT`/`ROLLBACK`, `LOCK TABLES`, `HANDLER`, `KILL`, `SHOW`, `DESCRIBE`, `EXPLAIN`, `WAITFOR`, toute autre instruction non `SELECT`/`WITH ... SELECT` | `statement-not-allowed` |
| `SELECT ... INTO OUTFILE/DUMPFILE`, `OPENROWSET(BULK ...)` | `file-output-forbidden` |
| `SELECT ... INTO <table>` (T-SQL), `INTO @var` (MySQL) | `select-into-forbidden` |
| `FOR UPDATE`, `FOR SHARE`, `LOCK IN SHARE MODE`, indicateurs de table T-SQL autres que `NOLOCK`, `READUNCOMMITTED`, `INDEX(...)`, `FORCESEEK`, `FORCESCAN`, `NOEXPAND` (`UPDLOCK`, `XLOCK`, `HOLDLOCK`, `TABLOCK(X)`, `ROWLOCK`, `PAGLOCK`, `SERIALIZABLE`, `REPEATABLEREAD`, `READPAST`...) | `lock-forbidden` |
| Nom en 3 parties vers une autre base que `Sources.Database` ou en 4 parties (T-SQL), `OPENQUERY`, `OPENDATASOURCE`, `OPENROWSET`, `OPENXML`, tables temporaires `#t`/`##t`, variables table | `out-of-source-reference` |
| `NEXT VALUE FOR` (incremente une sequence) | `sequence-forbidden` |
| Variable `@v` T-SQL ; variable utilisateur `@v` / affectation `:=` MySQL ; variables systeme `@@x` | `variable-not-allowed` |
| Fonction hors allow-list, fonction qualifiee par un schema (fonction utilisateur), methode CLR/XML `.method()` | `function-not-allowed` |

Les references aux schemas systeme (`information_schema`, `performance_schema`, `mysql`, `sys`, `INFORMATION_SCHEMA`, `sys.*`) ne sont pas des ecritures : voir US-30 (`indeterminate`).

### 4. Allow-list des fonctions (comparaison insensible a la casse, fonctions integrees non qualifiees)

- Communes : `COUNT`, `SUM`, `AVG`, `MIN`, `MAX`, `COALESCE`, `NULLIF`, `CAST`, `ABS`, `CEILING`, `FLOOR`, `ROUND`, `POWER`, `SQRT`, `SIGN`, `EXP`, `LOG`, `LOG10`, `PI`, `UPPER`, `LOWER`, `LTRIM`, `RTRIM`, `TRIM`, `REPLACE`, `REVERSE`, `LEFT`, `RIGHT`, `SUBSTRING`, `CONCAT`, `CONCAT_WS`, `ROW_NUMBER`, `RANK`, `DENSE_RANK`, `NTILE`, `LAG`, `LEAD`, `FIRST_VALUE`, `LAST_VALUE`, `CURRENT_TIMESTAMP`, `YEAR`, `MONTH`, `DAY`, `JSON_VALUE`.
- T-SQL : `CONVERT`, `TRY_CAST`, `TRY_CONVERT`, `ISNULL`, `IIF`, `CHOOSE`, `LEN`, `DATALENGTH`, `CHARINDEX`, `PATINDEX`, `STUFF`, `REPLICATE`, `SPACE`, `STR`, `FORMAT`, `STRING_AGG`, `GETDATE`, `GETUTCDATE`, `SYSDATETIME`, `SYSUTCDATETIME`, `SYSDATETIMEOFFSET`, `DATEADD`, `DATEDIFF`, `DATEDIFF_BIG`, `DATEPART`, `DATENAME`, `DATEFROMPARTS`, `EOMONTH`, `COUNT_BIG`, `STDEV`, `VAR`, `GROUPING`, `CUME_DIST`, `PERCENT_RANK`, `JSON_QUERY`, `ISJSON`, `NEWID` (non deterministe, sans effet de bord).
- MySQL : `IFNULL`, `IF`, `CHAR_LENGTH`, `LENGTH`, `LOCATE`, `INSTR`, `LPAD`, `RPAD`, `REPEAT`, `SUBSTRING_INDEX`, `GROUP_CONCAT`, `NOW`, `CURDATE`, `CURTIME`, `UTC_TIMESTAMP`, `DATE`, `TIME`, `DATE_ADD`, `DATE_SUB`, `DATEDIFF`, `TIMESTAMPDIFF`, `DATE_FORMAT`, `STR_TO_DATE`, `EXTRACT`, `HOUR`, `MINUTE`, `SECOND`, `WEEK`, `DAYOFWEEK`, `LAST_DAY`, `MOD`, `TRUNCATE`, `GREATEST`, `LEAST`, `CONVERT`, `JSON_EXTRACT`, `JSON_UNQUOTE`, `JSON_CONTAINS`, `JSON_LENGTH`, `UUID`, `RAND`, `CUME_DIST`, `PERCENT_RANK`, `STDDEV`, `VARIANCE`.
- Explicitement refusees (meme si un jour ajoutees par erreur, test de garde) : `SLEEP`, `BENCHMARK`, `GET_LOCK`, `RELEASE_LOCK`, `RELEASE_ALL_LOCKS`, `IS_FREE_LOCK`, `IS_USED_LOCK`, `LOAD_FILE`, `MASTER_POS_WAIT`, `SOURCE_POS_WAIT`, `WAIT_FOR_EXECUTED_GTID_SET`, `OPENROWSET`, `OPENQUERY`, `OPENDATASOURCE`, `OPENXML`, `xp_*`, `sp_*`, `fn_*` systeme.

### 5. Construction du modele neutre

Le builder de chaque dialecte produit un `QueryModel` (blocs, CTE, elements FROM avec alias, jointures `ON`/`USING`/`NATURAL`, elements de selection, references de colonnes avec `SourceSpan`, sous-requetes scalaires/`IN`/`EXISTS`/correlees, operations ensemblistes `UNION [ALL]`/`EXCEPT`/`INTERSECT`, `GROUP BY`/`HAVING`/`ORDER BY`/`LIMIT`/`TOP`/`OFFSET FETCH`, fonctions de fenetrage `OVER (PARTITION BY ... ORDER BY ...)`). Un noeud non traduit par le builder produit un diagnostic `unsupported` (US-30), jamais un silence.

### 6. Resolution contre le catalogue SQLite

1. Collecter les noms `(schema?, objet)` de toutes les `TableRef` ; une seule requete EF `AsNoTracking` sur `CatalogObjects` (+ `CatalogColumns`) de la source, filtre `Name` en `COLLATE NOCASE` (max 100 noms).
2. Schema par defaut d'un nom non qualifie : MySQL -> `Sources.Database` (absent : `error no-default-schema`) ; SQL Server -> `dbo` si l'objet y existe, sinon US-30 (`default-schema-unknown`).
3. Comparaison des noms : egalite ordinale d'abord ; sinon une seule correspondance insensible a la casse -> colonnes resolues (avertissement `case-differs` pour SQL Server), objets/schemas SQL Server resolus avec `case-differs`, objets/schemas MySQL -> US-30 (`identifier-case-ambiguous`).
4. Portees : chaque bloc expose ses relations (`alias` ou nom d'objet) ; CTE visibles dans le bloc `WITH` et ses descendants, en ordre de declaration (une CTE `RECURSIVE` se voit elle-meme) ; tables derivees et CTE exposent les noms de leur projection (alias, nom de colonne, liste de colonnes explicite) ; `*` et `t.*` sont etendus avec les colonnes actives.
5. Colonne qualifiee `q.c` : relation `q` du bloc courant puis des blocs englobants (correlation) ; qualifiee `s.t.c` acceptee. Non qualifiee `c` : une seule relation du bloc la porte -> resolue ; plusieurs -> `error ambiguous-column` ; aucune -> blocs englobants ; puis alias de selection (dans `ORDER BY` pour les deux dialectes ; `GROUP BY`/`HAVING` pour MySQL) ; sinon introuvable.
6. Introuvable avec preuve suffisante (US-30 `CatalogEvidence`) : `error unknown-schema`, `unknown-object`, `unknown-column`, `unknown-alias` (qualifiant non lie). Objet ou colonne `retired` -> `error retired-object` / `retired-column`. Objet ignore (R2 `IsIgnored`) -> resolu + `warning object-ignored`.
7. Coherences : `duplicate-alias` (deux relations exposees sous le meme nom dans un bloc), `cte-column-count-mismatch`, `derived-column-count-mismatch`, `set-operation-column-count-mismatch`, `order-by-ordinal-out-of-range` (toutes `error`).
8. `references[]` : objets, CTE, tables derivees resolus avec leurs alias ; `objectId` pour lien vers la fiche catalogue.

### 7. Statut

Calcule selon [ARCHITECTURE-R4](../ARCHITECTURE-R4.md#contrat-analysisresult-rest-et-mcp). Tant que US-31 n'est pas livree, `plan` vaut `{ requested, state: "absent", reason: "not-requested" }` (ou `disabled` si `requestPlan=true`) et aucun `IPlanCollector` n'est enregistre : invalide ou non, aucun plan n'est demande.

## Limites chiffrees

Texte 65 536 octets ; 100 objets distincts ; profondeur 32 ; 20 000 jetons ; 2 s ; 200 diagnostics (voir ARCHITECTURE-R4). Prechauffage optionnel : une analyse MySQL factice `SELECT 1` dans un `IHostedService` au demarrage de `serve` (pas en `mcp stdio`), sans bloquer le demarrage.

## Frontend

`AnalysisView.vue` : liste des sources (`GET /api/sources`), zone de texte monospace (compteur d'octets, blocage au-dela de 65 536), bouton *Analyser*. `ValidationPanel.vue` : badge de statut (libelles `Valide dans le perimetre controle`, `Invalide`, `Non supporte`, `Indetermine`), message, `scopeNote` toujours affichee ; `DiagnosticList.vue` : severite, code, message, ligne:colonne (clic -> selection dans la zone de texte), mention de troncature. Aucun texte SQL n'est conserve apres navigation.

## Securite

- Aucune connexion a la source pendant la validation (pas d'`IPlanCollector` appele ; verifie par test).
- Le texte SQL n'est jamais journalise ni persiste : `AnalyzeSqlEndpoints` ne journalise que longueur, dialecte, statut, duree, `correlationId`. Le corps de requete est exclu du journal HTTP.
- Le parseur s'execute avec budget de temps et limites de taille (deni de service local).
- Les noms d'objets dans les messages proviennent du texte soumis ou du catalogue, jamais d'une source distante.

## Tests

| Critere | Test |
|---|---|
| CA1 requete supportee avec alias, jointures, CTE, sous-requetes -> `valid` explique | `SqlValidatorTests.Valid_query_with_aliases_joins_cte_and_subqueries_is_valid` (theorie, un cas par dialecte : CTE recursive, table derivee, `EXISTS` correle, `UNION`, `USING`, fenetrage) ; `ReferenceResolverTests.Resolves_alias_cte_derived_and_correlated_columns` ; API `AnalyzeSqlTests.Valid_query_returns_200_valid_with_references_and_scope_note`. |
| CA2 colonne absente -> `invalid` | `ReferenceResolverTests.Unknown_column_is_error_with_position` (+ `Ambiguous_column`, `Unknown_alias`, `Retired_column`). |
| CA2 ecriture / plusieurs instructions / fonction interdite -> `invalid` | `StatementPolicyTests.Write_ddl_and_procedures_are_forbidden` (theorie sur tous les codes du tableau §3, deux dialectes) ; `Multiple_statements_are_forbidden` (`;` interne, `GO`) ; `Single_trailing_semicolon_is_tolerated` ; `FunctionAllowListTests.Forbidden_functions_are_rejected` (`SLEEP`, `BENCHMARK`, `GET_LOCK`, `LOAD_FILE`, `dbo.fn()`, `OPENROWSET`) et `Allow_list_never_contains_forbidden_names` ; `MySqlPreChecksTests.Executable_comment_is_forbidden`. |
| CA2 aucun plan demande | `AnalyzeSqlTests.Invalid_query_never_calls_plan_collector` (`FakePlanCollector` : 0 ouverture, `requestPlan=true`, `plan.reason` different de `available`). |
| Bornes | `AnalyzeSqlTests.Sql_over_65536_bytes_returns_400`, `Empty_sql_returns_400`, `Unknown_source_returns_404`, `Missing_csrf_header_returns_403` ; `CorpusTests` (corpus tsql/mysql) ; `AnalyzeSqlLoggingTests.Sql_text_is_never_logged` (sentinelle dans la requete, journaux captures). |
| Frontend | Vitest `ValidationPanel.spec.ts` (badge par statut, `scopeNote` visible), `DiagnosticList.spec.ts` (position, troncature). |

## Hors perimetre

`unsupported`/`indeterminate` detailles (US-30) ; plans (US-31 a US-33) ; outil MCP (US-34) ; parametres de requete (`@p`, `?`) : refuses en R4 (`variable-not-allowed`) ; historique des analyses ; analyse des permissions reelles en production.
