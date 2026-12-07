# Spec technique - US-31 - Autoriser explicitement les plans

| Champ | Valeur |
|---|---|
| Story | [US-31](./us.md) |
| Increment | R4 |
| Statut | Prete |
| ADR | 0004, 0008, 0009, 0011 (Proposee) |
| Architecture commune | [ARCHITECTURE-R4](../ARCHITECTURE-R4.md) |
| Slice code | `src/DataDico/Features/Analysis/PlanSettings` |

## Fichiers

- `Features/Analysis/PlanSettings/PlanSettingsEndpoints.cs` : `PUT /api/sources/{id}/plan-settings`.
- `PlanSettings/PlanGate.cs` : decision pure (sans E/S reseau) `PlanDecision Decide(bool requested, SourceEntity source, ValidationResult validation, SecretStatus secret)`.
- `Features/Analysis/EstimatedPlan/IPlanCollector.cs` (contrat, implementations en US-32/33), `PlanCollectorRegistry.cs` (resolution par moteur), `PlanConcurrencyLimiter.cs` (`SemaphoreSlim(4)`).
- `Shared/Catalog/SourceEntity.cs` : `PlansEnabled`, `PlansEnabledAt` ; migration `SourcePlansEnabled`.
- `Features/Sources/DeclareSource/SourceResponse.cs` : champ `plansEnabled` (lecture seule) ; `DeclareSourceEndpoints` (PUT) : remise a `false` si la cible de connexion change (voir regles). Modification justifiee : la source est l'entite portant l'autorisation.
- `Features/Analysis/AnalyzeSql/AnalyzeSqlHandler.cs` : appel de `PlanGate` puis, si autorise, du collecteur.
- Frontend : `features/sources/PlanSettingsToggle.vue` (dans la fiche source), case "Demander le plan estime" dans `AnalysisView.vue`, `PlanPanel.vue` (etat absent + raison).
- Tests : `tests/DataDico.Tests/Features/Analysis/FakePlanCollector.cs`.

## Contrats

`PUT /api/sources/{id}/plan-settings` `{ "plansEnabled": true }` -> 200 :

```json
{ "sourceId": "...", "plansEnabled": true, "plansEnabledAt": "2026-12-07T21:00:00Z",
  "requirements": { "connectionConfigured": true, "secretAvailable": true,
                    "permissionsHint": "mysql: SELECT (et SHOW VIEW pour les vues) sur les objets analyses ; sqlserver: SHOWPLAN sur la base et SELECT sur les objets analyses" } }
```

Erreurs : `400 validation-failed` (corps absent, `plansEnabled` non booleen), `404 source-not-found`, `403` sans `X-DataDico-Request` (ADR-0009). Activer une source `not-configured` est accepte (la raison sera `not-configured` a l'analyse).

`AnalysisRequest.requestPlan` (REST) / `includePlan` (MCP) : booleen, defaut `false`.

```csharp
public interface IPlanCollector {
    string Engine { get; }   // "mysql" | "sqlserver"
    Task<PlanResult> CollectAsync(PlanConnectionTarget target, string validatedSql, CancellationToken ct);
}
```

`PlanConnectionTarget` : parametres de connexion construits en memoire (ADR-0008), jamais serialisable ni journalisable (`ToString()` redefini sans secret).

## Regles / Algorithme

`PlanGate.Decide`, dans cet ordre (premiere condition vraie = raison) :

1. `requested == false` -> `not-requested`.
2. `source.PlansEnabled == false` -> `disabled` ("Plans desactives pour cette source ; un administrateur peut les activer dans la fiche source.").
3. `validation.status != valid` -> `not-eligible` (message precisant le statut).
4. connexion non configuree -> `not-configured` ; secret non resolu -> `secret-missing`.
5. sinon `allowed` : le handler acquiert `PlanConcurrencyLimiter` (attente max 5 s, sinon `busy`) puis appelle `IPlanCollector` du moteur.

- Seule l'etape 5 ouvre une connexion ; les etapes 1 a 4 n'effectuent aucune E/S reseau. La resolution du secret (etape 4) est locale (env / `secrets.json`).
- La validation est toujours executee et renvoyee, quelle que soit la decision.
- `PlansEnabled` vaut `false` a la creation d'une source (`POST /api/sources`), apres migration pour les sources existantes, et est remis a `false` (avec `PlansEnabledAt = null`) par un `PUT /api/sources/{id}` qui modifie `engine`, `host`, `port`, `database` ou `username` (nouvelle cible = nouvelle autorisation). Modifier libelle, description ou `secretRef` ne le change pas.
- Aucun import (instantane ou dictionnaire enrichi) ni export ne lit ou n'ecrit `PlansEnabled` (configuration locale, ADR-0008).
- Aucun outil MCP ne modifie `PlansEnabled` : un assistant IA ne peut pas elargir ses acces.
- L'interface locale est l'acteur "administrateur" (pas d'authentification, ADR-0009).

## Limites chiffrees

Plans simultanes : 4 par processus, attente 5 s (`busy`). Pas de limite de frequence par source en R4.

## Frontend

- `PlanSettingsToggle.vue` : interrupteur "Autoriser les plans estimes", texte explicatif (connexion supplementaire a la base, droits requis par moteur, aucune execution), confirmation a l'activation, date d'activation ; desactivation immediate sans confirmation.
- `AnalysisView.vue` : case "Demander le plan estime" decochee par defaut a chaque ouverture (non memorisee) ; si la source n'a pas `plansEnabled`, case active mais info-bulle "plans desactives pour cette source" ; la reponse affiche la raison.
- `PlanPanel.vue` : etat `absent` -> libelle de la raison ; jamais affiche comme erreur de validation.

## Securite

- Double consentement : activation par source + demande explicite par analyse (EF-13).
- Une analyse sans demande explicite n'ouvre aucune connexion (verifie par compteur du collecteur factice et, en integration, par absence de session `DataDico-plan` cote serveur).
- `PlanConnectionTarget` construit a la volee, `PersistSecurityInfo=false`, jamais conserve apres l'appel.

## Tests

| Critere | Test |
|---|---|
| CA1 source nouvelle -> plan desactive avec raison, validation conservee | `PlanSettingsTests.New_source_has_plans_disabled` ; `AnalyzeSqlTests.Plan_requested_on_disabled_source_returns_disabled_and_validation` (statut `valid` + `plan.reason = disabled`, collecteur factice 0 appel) ; `MigrationTests.SourcePlansEnabled_defaults_existing_sources_to_false`. |
| CA2 source activee + requete valide + demande explicite -> transmis | `AnalyzeSqlTests.Enabled_source_valid_query_explicit_request_calls_collector_once` (collecteur factice renvoie un plan, `plan.state = available`). |
| CA2 sans demande explicite -> aucune connexion | `AnalyzeSqlTests.Without_explicit_request_no_plan_connection_is_opened` (source activee, `requestPlan` absent puis `false` : 0 appel) ; integration `PlanConnectionAuditTests.No_plan_session_without_explicit_request` (MySQL : aucune connexion de l'utilisateur `dd_plan_ok` dans `performance_schema.events_statements_history_long` ; SQL Server : aucun evenement `dd_plan_audit`). |
| Ordre et raisons | `PlanGateTests` (theorie : `not-requested`, `disabled`, `not-eligible` pour `invalid`/`unsupported`/`indeterminate`, `not-configured`, `secret-missing`, `allowed`) ; `PlanConcurrencyLimiterTests.Fifth_concurrent_plan_waits_then_busy`. |
| Remise a zero | `DeclareSourceTests.Changing_connection_target_disables_plans`, `Changing_label_keeps_plans_enabled` ; `ExportTests.Plans_enabled_is_not_exported`. |
| API | `PlanSettingsTests.Put_requires_csrf_header`, `Unknown_source_returns_404`, `Invalid_body_returns_400`. |
| Frontend | Vitest `PlanSettingsToggle.spec.ts` (confirmation a l'activation), `AnalysisView.spec.ts` (case decochee par defaut, `requestPlan` envoye seulement si cochee). |

## Hors perimetre

Identifiants distincts pour les plans (meme compte que l'extraction en R4, voir questions ouvertes R4) ; quotas par source ; activation via MCP.
