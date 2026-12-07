# Revue lead dev - US-36 - Diagnostiquer les operations

| Champ | Valeur |
|---|---|
| Story | [US-36](./us.md) |
| Spec | [spec-technique.md](./spec-technique.md) |
| Date | 2026-12-07 |
| Verdict | **Approuvee** |

## Perimetre revu

- `Shared/Operations/Operation.cs`, `OperationContext.cs`, `OperationRegistry.cs`.
- `Features/Operations/TrackOperation/TrackOperationEndpoints.cs`, `README.md` ; `Features/Hosting/Startup/AppHost.cs` (journalisation).
- Frontend : `features/operations/OperationDetail.vue`, `OperationsView.vue`, `operationsApi.ts`, `api/types.ts`.
- Tests : `Shared/SharedUnitTests.cs` (`OperationRegistryTests`), `Extraction/ExtractSchemaTests.cs`, `Security/SecretLeakTests.cs`, `features/operations/OperationDetail.spec.ts`.

## Commandes executees

| Commande | Resultat |
|---|---|
| `dotnet test tests/DataDico.Tests --filter "Category!=Integration"` | Reussi : 110 reussis, 0 echec, 0 ignore (filtre sans effet, integration dans un projet separe). |
| `npm test` (`src/DataDico.Web`) | Reussi : 5 fichiers, 13 tests (dont `OperationDetail.spec.ts` : badge incomplet, echec avec etape sans telechargement). |
| Script jetable (`dotnet run`, supprime ensuite) : `AddSimpleConsole(SingleLine, IncludeScopes)` + `BeginScope(new Dictionary<string, object>{["CorrelationId"]="abc123"})` | Sortie : `info: Test[0] => System.Collections.Generic.Dictionary`2[System.String,System.Object] Operation terminee` : la valeur de correlation n'est pas ecrite. |
| `docker compose run --rm --build tests` | Non execute ici ; resultat rapporte par l'orchestrateur. |

## Conformite

| Element | Constat |
|---|---|
| CA1 etats | 5 etats (`Operation.cs:3-11`), transitions uniques sous verrou (`OperationContext.cs:78-89`), annulation utilisateur distincte du delai (`OperationRegistry.cs:45-52`). `complete=false` -> `succeeded` + `snapshotComplete=false` + avertissements ; badge *incomplet* dans `OperationDetail.vue:43` et `OperationsView.vue:28`. Tests : `State_transitions_pending_running_succeeded`, `Failed_operation_is_never_reported_succeeded`, `Incomplete_scope_is_flagged_on_operation`, `Timeout_*`, `Cancel_stops_running_extraction`. |
| CA2 diagnostic (reponse) | `error` = `code`, message francais fixe, `step` fige a l'echec, `providerErrorCode` ; `correlationId` genere a la creation et expose ; affiches par `OperationDetail.vue:47-51`. Aucune exception inattendue ne fuit son message (`Unexpected_exception_is_failed_without_message`). |
| CA2 diagnostic (journaux) | Debut/fin, etape, compteurs, categorie journalises sans SQL ni secret (`OperationRegistry.cs:38`, `:59`, `:63-64`). **Correlation absente des journaux effectifs** : voir B1. |

## Constats bloquants initiaux (corriges)

### B1 - `correlationId` illisible dans les journaux de l'operation

- **Fichier** : `src/DataDico/Shared/Operations/OperationRegistry.cs:37` (portee), `:38`, `:59`, `:63-64` (messages) ; journalisation configuree `src/DataDico/Features/Hosting/Startup/AppHost.cs:35-36` (seul fournisseur : `SimpleConsole`).
- **Probleme** : la correlation n'est portee que par une portee `Dictionary<string, object>`. Le formateur `SimpleConsole` ecrit une portee via `ToString()` : la console affiche `=> System.Collections.Generic.Dictionary`2[System.String,System.Object]`, jamais la valeur (verifie, voir commandes). Les messages eux-memes ne contiennent ni `CorrelationId` ni `OperationId`. Aucun test ne le detecte (`LogSink.BeginScope` renvoie `null`, `tests/DataDico.Tests/Infrastructure/TestApp.cs:159`).
- **Impact** : la spec exige un `correlationId` "present dans les journaux de l'operation et dans la reponse" ; l'identifiant affiche a l'utilisateur ne permet pas de retrouver les journaux de l'echec (CA2 "une correlation" inexploitable).
- **Correction attendue** : faire apparaitre la valeur dans chaque journal d'operation, par exemple en ajoutant `{CorrelationId}` (et `{OperationId}`) aux gabarits des trois messages, ou en ouvrant la portee avec un gabarit (`logger.BeginScope("CorrelationId={CorrelationId} OperationId={OperationId}", ...)`, dont le `ToString()` est formate). Ajouter un test qui demarre une operation en echec et verifie que les journaux captures contiennent le `correlationId` expose par `GET /api/operations/{id}` (si la portee est retenue, faire enregistrer les portees par `LogSink`).

## Constats non bloquants

1. **Ecart accepte** : noms de tests differents de la spec (`Incomplete_scope_is_flagged_on_operation` pour `Incomplete_snapshot_is_flagged` ; pas de `TrackOperationTests.Failed_operation_exposes_step_cause_and_correlation` : etape + cause + correlation verifiees au niveau registre par `Failed_operation_is_never_reported_succeeded`, et categorie seule au niveau API par `Source_failure_marks_operation_failed_with_category`).
2. Aucun test n'affirme l'absence de texte SQL de source dans les journaux (l'introspecteur factice n'execute pas de SQL) ; la revue de code ne releve aucune journalisation de `CommandText` (`IntrospectorBase.cs:80-86`).

## Suivi du constat bloquant

**Verdict limite a la correction : Approuvee** ; suite Docker reconstruite reussie (voir ci-dessous).

- `src/DataDico/Shared/Operations/OperationRegistry.cs:37-40,59-67` inscrit les identifiants dans les messages et une portee formatee.
- `tests/DataDico.Tests/Extraction/ExtractSchemaTests.cs:103-116` confronte la correlation exposee par l'API au message de fin d'une operation en echec. L'ancien message ne contenait pas cette valeur ; mutation non executee.
- `dotnet test` : 137 tests unitaires reussis ; 22 tests d'integration ignores.
- `docker compose run --rm tests` : succes, 110 tests unitaires et 18 d'integration ; image ancienne, non probante pour les corrections actuelles. Les sources sont copiees dans l'image par `tests/Dockerfile`.

Constats bloquants restants dans ce perimetre : aucun. Constats non bloquants : aucun nouveau.

## Validation finale R1

`docker compose run --rm --build tests` : 13 tests Vitest, 141 tests .NET unitaires/API et 22 tests d'integration MySQL et SQL Server reussis, aucun echec ni test ignore. Image reconstruite apres les corrections.
