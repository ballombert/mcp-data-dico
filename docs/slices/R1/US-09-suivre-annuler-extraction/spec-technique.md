# Spec technique - US-09 - Suivre, annuler et comprendre une extraction

| Champ | Valeur |
|---|---|
| Story | [US-09](./us.md) |
| Increment | R1 |
| Statut | Prete |
| ADR | 0010 |
| Architecture commune | [ARCHITECTURE-R1](../ARCHITECTURE-R1.md) |
| Slice code | `src/DataDico/Features/Operations/TrackOperation` |

## Fichiers

- `Shared/Operations/OperationRegistry.cs` (singleton), `Operation.cs`, `OperationContext.cs`.
- `Features/Operations/TrackOperation/TrackOperationEndpoints.cs`.
- Frontend : `features/operations/OperationsView.vue`, `OperationDetail.vue` (sondage 1 s tant que `pending`/`running`).

## Contrat

`OperationResponse` : `id`, `kind` (`extraction`), `sourceId`, `state` (`pending|running|succeeded|failed|cancelled`), `step`, `counters` (`objects`, `columns`), `startedAt`, `endedAt`, `error` (`{ code, message, step, providerErrorCode }`), `correlationId`, `snapshotAvailable`, `snapshotComplete`, `warnings`.

| Route | Reponse |
|---|---|
| `GET /api/operations?sourceId=` | 200, 100 plus recentes |
| `GET /api/operations/{id}` | 200 / 404 `operation-not-found` |
| `POST /api/operations/{id}/cancel` | 202 si en cours ; 409 `operation-already-finished` avec l'etat final sinon |

## Regles

- Chaque operation a son `CancellationTokenSource`, lie au delai d'extraction (10 min) ; le delai produit `failed/timeout`, l'annulation utilisateur `cancelled`.
- Annulation ou echec : fichier temporaire supprime, aucun instantane, catalogue jamais touche (l'extraction n'ecrit pas dans SQLite).
- Une annulation recue apres `succeeded` renvoie 409 avec `state: succeeded`.
- Etat partage protege par verrou ; lecture par copie immuable.

## Tests

| Critere | Test |
|---|---|
| CA1 annulation | `OperationRegistryTests.Cancel_running_operation_sets_cancelled_and_no_snapshot` ; `TrackOperationTests.Cancel_finished_operation_returns_409`. |
| CA2 coupure / delai | `OperationRegistryTests.Timeout_sets_failed_timeout_with_step` ; `ExtractSchemaTests.Failed_extraction_leaves_catalog_unchanged` (introspecteur factice levant `SourceException(unreachable)` a l'etape `reading-columns`). |
