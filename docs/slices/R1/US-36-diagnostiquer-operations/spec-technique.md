# Spec technique - US-36 - Diagnostiquer les operations

| Champ | Valeur |
|---|---|
| Story | [US-36](./us.md) |
| Increment | R1 |
| Statut | Prete |
| ADR | 0010 |
| Architecture commune | [ARCHITECTURE-R1](../ARCHITECTURE-R1.md) |
| Slice code | `src/DataDico/Features/Operations/TrackOperation` |

## Conception

Etend US-09 :

- Etats exposes : `pending`, `running`, `succeeded`, `failed`, `cancelled`. Une extraction avec `complete=false` est `succeeded` avec `snapshotComplete: false` et ses avertissements : jamais presentee comme complete.
- `error` : `code` (categorie), `message` francais fixe, `step` (etape au moment de l'echec), `providerErrorCode`.
- `correlationId` : genere a la creation de l'operation, present dans les journaux de l'operation et dans la reponse.
- Journalisation : debut/fin d'operation, etape, compteurs, categorie d'erreur ; jamais de SQL de source, de secret, ni de contenu de document.
- Frontend : `OperationDetail.vue` affiche etat, etape, compteurs, erreur, `correlationId` ; badge *incomplet* si `snapshotComplete=false`.

## Tests

| Critere | Test |
|---|---|
| CA1 etats | `OperationRegistryTests.State_transitions_pending_running_succeeded` ; `Failed_operation_is_never_reported_succeeded` ; `Incomplete_snapshot_is_flagged`. |
| CA2 diagnostic | `TrackOperationTests.Failed_operation_exposes_step_cause_and_correlation` ; `SecretLeakTests` (journaux). |
