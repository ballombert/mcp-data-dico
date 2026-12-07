# Spec technique - US-20 - Resoudre un conflit d'annotation

| Champ | Valeur |
|---|---|
| Story | [US-20](./us.md) |
| Increment | R2 |
| Statut | Prete |
| ADR | 0003, 0004, 0010, 0015 (Proposee) |
| Architecture commune | [ARCHITECTURE-R2](../ARCHITECTURE-R2.md) |
| Slice code | `src/DataDico/Features/Import/ResolveConflicts` |

## Fichiers

- `Features/Import/ResolveConflicts/ResolveConflictsEndpoints.cs`, `ResolveConflictsHandler.cs`, `ResolutionRequest.cs`, `README.md`.
- `Shared/Sync/AnnotationMerge.cs` : detection des conflits (sources, objets, colonnes) ; `Shared/Sync/RelationMerge.cs` : conflits de relations.
- `Shared/Sync/ImportPlan.cs`, `ImportPlanner.cs` (empreinte, choix), `PreviewStore.cs` (`Resolutions`, `PreviewVersion`, verrou par apercu).
- Modifie : `Features/Import/ApplyImport/ApplyImportHandler.cs` : applique uniquement les remplacements choisis, verifie `previewVersion` et l'empreinte.
- Frontend : `features/import/ConflictsTable.vue`, `importApi.ts`.

## Contrats

Element de conflit (dans `annotations.items` / `relations.items` de l'apercu et dans `GET .../conflicts`) :

```json
{ "id": "c17", "target": { "type": "column", "schema": "dd_sales", "object": "orders", "column": "status" },
  "local": { "descriptionStatus": "documented", "description": "Etat (corrige)", "isSensitive": false,
             "enumValues": [{ "value": "P", "label": "En preparation" }] },
  "incoming": { "descriptionStatus": "documented", "description": "Etat", "isSensitive": false, "enumValues": [] },
  "differences": ["description", "enumValues"], "choice": "keep-local" }
```

`target.type` : `source`, `object`, `column`, `relation` (`relationKey`, `local`/`incoming` = nom, description, paires). `id` est opaque, stable pour la duree de l'apercu.

| Route | Succes | Erreurs |
|---|---|---|
| `GET /api/imports/{previewId}/conflicts?type=&page=&pageSize=` | 200 `{ items, total, page, pageSize, previewVersion }` | 404 `preview-not-found` |
| `PUT /api/imports/{previewId}/resolutions` | 200 apercu complet mis a jour | 400 `validation-failed` (`unknown-conflict-item`, `invalid-choice`, `too-many-resolutions`), 404 `preview-not-found` |
| `POST /api/imports/{previewId}/apply` `{ "previewVersion": n }` | 200 (R1) + `counts.annotationsReplaced`, `counts.annotationsKept` | R1 + 409 `preview-changed`, 409 `preview-stale` (`reason`, `items`) |

`ResolutionRequest` (remplacement complet des choix) : `{ "all": "keep-local", "items": [{ "id": "c17", "choice": "replace" }] }` ; `all` optionnel (defaut `keep-local`), `choice` : `keep-local` ou `replace`.

## Donnees

Aucune migration. Les choix vivent dans l'apercu en memoire (TTL 30 min, ADR-0010).

## Regles

1. Conflit (`AnnotationMerge`) : entite presente localement, annotation locale non vide, annotation entrante presente et differente champ a champ (ordinal ; `enumValues` compare ordre compris). Local vide -> ajout automatique (`added`) ; entrant absent ou egal -> `unchanged` ; aucun conflit sans difference reelle.
2. Relations : correspondance par `key` puis signature ; nom, description ou paires differents -> conflit.
3. Choix par defaut `keep-local` pour tout conflit, y compris apres `PUT resolutions` qui ne cite pas l'element et sans `all`.
4. `PUT resolutions` : sous verrou de l'apercu, valider les `id`, enregistrer, `previewVersion++`, recalculer les compteurs.
5. `apply` : `previewVersion` different -> 409 `preview-changed` (l'utilisateur doit revoir l'apercu courant). Puis plan reconstruit sous `BEGIN IMMEDIATE` ; l'empreinte inclut `AnnotationVersion`/`Version` de chaque entite ciblee par un ajout ou un conflit : une edition locale concurrente (US-16, US-18) -> rollback, 409 `preview-stale` `reason: annotation-changed`, `items` = cibles modifiees.
6. Remplacement : copie integrale de l'annotation entrante (ou de la relation), `AnnotationVersion++` / `Version++`, `AnnotatedAt = now`. `keep-local` : aucune ecriture sur l'entite.
7. Les choix ne s'appliquent qu'aux elements de conflit de l'apercu ; aucune autre annotation locale non vide n'est modifiee.

## Frontend

- `ConflictsTable.vue` : une ligne par conflit, colonnes *Local* / *Importe* avec differences surlignees, bouton radio *Conserver le local* (preselectionne) / *Remplacer* ; actions de masse *Tout conserver* / *Tout remplacer* (choix explicite) ; pagination via `GET conflicts`.
- Confirmation d'application resumant le nombre de remplacements ; envoie `previewVersion`.
- Sur 409 `preview-stale` : relance automatique de l'apercu (fichier conserve en memoire ou `snapshotOperationId`) et bandeau *Le catalogue a change depuis l'apercu : verifiez de nouveau les conflits.* ; les choix repartent sur *Conserver le local*.

## Tests

| Critere | Test |
|---|---|
| CA1 deux versions visibles, defaut local | `ResolveConflictsTests.Preview_shows_local_and_incoming_with_keep_local_default` ; `ResolveConflictsTests.Apply_without_resolution_keeps_local` ; `AnnotationMergeTests` (theorie : local vide -> ajout, egal -> inchange, different -> conflit, ordre d'enumeration different -> conflit). |
| CA2 seul le remplacement approuve applique ; edition concurrente impose une nouvelle verification | `ResolveConflictsTests.Only_explicitly_replaced_items_are_applied` (3 conflits, 1 `replace`) ; `ResolveConflictsTests.Concurrent_annotation_edit_makes_apply_stale` (PUT annotation entre apercu et application -> 409 `annotation-changed`, catalogue inchange) ; `ResolveConflictsTests.Outdated_preview_version_returns_preview_changed`. |
| Relations | `ResolveConflictsTests.Relation_conflict_by_key_can_be_replaced` ; `RelationMergeTests` (correspondance par cle puis signature). |
| Bornes | `ResolveConflictsTests.Unknown_item_id_returns_400` ; `ResolveConflictsTests.Conflicts_are_paged_without_loss` (600 conflits). |

## Hors perimetre

Fusion champ par champ (le choix porte sur l'annotation entiere de l'element) ; conservation des choix apres reprise d'un apercu perime ; conflits sur la partie technique (non appliquee pour un dictionnaire enrichi).
