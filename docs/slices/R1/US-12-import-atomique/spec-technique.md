# Spec technique - US-12 - Confirmer un import atomique

| Champ | Valeur |
|---|---|
| Story | [US-12](./us.md) |
| Increment | R1 |
| Statut | Prete |
| ADR | 0004, 0010 |
| Architecture commune | [ARCHITECTURE-R1](../ARCHITECTURE-R1.md) |
| Slice code | `src/DataDico/Features/Import/ApplyImport` |

## Fichiers

- `Features/Import/ApplyImport/ApplyImportEndpoints.cs`, `ApplyImportHandler.cs`.
- `Features/Import/ImportDiff.cs`, `PreviewStore.cs` (partages du domaine Import).
- Frontend : boutons *Appliquer* / *Abandonner* dans `ImportView.vue`.

## Contrat

- `POST /api/imports/{previewId}/apply` -> 200 `{ "result": "applied" | "no-changes", "sourceId", "revision", "counts": {…} }`.
- `DELETE /api/imports/{previewId}` -> 204 (abandon ; idempotent).
- Erreurs : 404 `preview-not-found` (expire ou abandonne) ; 409 `preview-stale` (revision de la source changee, ou source creee entre-temps avec la meme cle) ; 409 `preview-already-applied`.

## Algorithme

1. Retirer l'apercu du `PreviewStore` (consommation unique, verrou).
2. Transaction SQLite `BEGIN IMMEDIATE` :
   - creer la source (`resolution=create`) ou l'alias (`associate`) ;
   - verifier `Source.Revision == preview.revision` ; sinon rollback + 409 ;
   - recalculer le diff sur l'etat courant (doit etre identique a l'apercu) ;
   - upsert des objets et colonnes (colonnes disparues -> `retired`) ; retraits/reactivations d'objets ;
   - `Revision++`, `LastImportedAt`, `UpdatedAt`.
3. Commit. Le jeton d'annulation de la requete n'est plus observe a partir du commit : un client qui se deconnecte apres le commit retrouvera l'import applique (lecture de la source).
4. Diff vide -> `no-changes`, aucune ecriture, revision inchangee.

## Tests

| Critere | Test |
|---|---|
| CA1 tout ou rien | `ApplyImportTests.Apply_makes_all_changes_visible` ; `ApplyImportTests.Failure_before_commit_rolls_back` (intercepteur EF qui leve pendant `SaveChanges`). |
| CA2 abandon / apercu perime | `ApplyImportTests.Abandoned_preview_cannot_be_applied` ; `ApplyImportTests.Stale_preview_returns_409` (second import applique entre apercu et application). |
| CA3 annulation apres commit | `ApplyImportTests.Client_abort_after_commit_keeps_import_applied` (jeton annule dans un intercepteur post-commit ; la source a la revision incrementee). |
