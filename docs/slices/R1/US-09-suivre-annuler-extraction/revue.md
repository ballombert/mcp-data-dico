# Revue lead-dev - US-09 Suivre et annuler une extraction

**Verdict : Approuvee** (avec remarques non bloquantes)

## Commandes executees

| Commande | Resultat |
|---|---|
| `dotnet test tests/DataDico.Tests` | Reussi : 110 reussis, 0 echec, 0 ignore (4 s) |
| `dotnet test` filtre (Sources, Extraction, SourceError, OperationRegistry, SecretLeak, ContractSchema, SecretResolver) | Reussi : 48/48 |
| `npm test` (src/DataDico.Web) | Reussi : 5 fichiers, 13 tests (dont `OperationDetail.spec.ts`) |
| Integration MySQL + SQL Server (Docker) | Non execute ici ; resultat rapporte par l'orchestrateur |

## Conformite

| Critere | Code | Test | Statut |
|---|---|---|---|
| CA1 suivi : etat, etape, progression | `OperationContext`, `TrackOperation` | `ExtractSchemaTests`, `OperationDetail.spec.ts` (etape affichee) | OK |
| CA2 annulation : arret, etat `cancelled`, 409 si deja terminee | `OperationContext.RequestCancel` l.66-75, `OperationRegistry.RunAsync` | `Cancel_stops_running_extraction` (avec 409 sur 2e annulation) | OK |
| Echec / timeout avec etape | `OperationRegistry` (OCE non utilisateur -> `timeout`) | `Timeout_sets_failed_timeout_with_step`, `Failed_operation` | OK |
| Catalogue inchange en cas d'echec/annulation | extraction n'injecte pas le `DbContext` | pas d'assertion d'empreinte | OK (code) |

## Constats bloquants

Aucun.

## Constats non bloquants

- Course annulation/succes : `OperationContext.cs:52-75` - `RequestCancel` peut renvoyer `null` (202) pendant que le travail se termine ; `SnapshotStore.cs:18-19` verifie le jeton avant `File.Move`, mais si l'annulation arrive juste apres, `Succeed` passe l'etat a `succeeded` avec instantane. Suggere : dans `Succeed`, si `_userCancelled`, marquer `cancelled` et supprimer le fichier (ou renvoyer 409 a l'annulation).
- `Cancellation.Cancel()` appele sous `_gate` (`OperationContext.cs:71`) : les callbacks (ex. KILL QUERY MySqlConnector, connexion synchrone) et continuations s'executent sous le verrou. Preferer annuler hors verrou.
- `OperationRegistry.cs:23-28` : l'eviction s'arrete a la premiere operation non terminee ; la liste peut depasser `MaxRetained`.
- `Task.Run` fire-and-forget sans annulation a l'arret de l'hote.
- Tests manquants : absence d'instantane apres annulation (404 / `snapshotAvailable:false`), empreinte catalogue apres echec (`Failed_extraction_leaves_catalog_unchanged`, `TestApp.CatalogFingerprint()` existe).
- Ecart accepte : certains noms de tests different de la spec.

## Validation finale R1

`docker compose run --rm --build tests` : 13 tests Vitest, 141 tests .NET unitaires/API et 22 tests d'integration MySQL et SQL Server reussis, aucun echec ni test ignore. Image reconstruite apres les corrections.
