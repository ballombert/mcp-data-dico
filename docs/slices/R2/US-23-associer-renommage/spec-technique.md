# Spec technique - US-23 - Associer un renommage explicitement

| Champ | Valeur |
|---|---|
| Story | [US-23](./us.md) |
| Increment | R2 |
| Statut | Prete |
| ADR | 0003, 0004, 0005, 0010, 0015 (Proposee) |
| Architecture commune | [ARCHITECTURE-R2](../ARCHITECTURE-R2.md) |
| Slice code | `src/DataDico/Features/Sync/RenameMapping` |

## Fichiers

- `Features/Sync/RenameMapping/RenameMappingEndpoints.cs`, `RenameMappingHandler.cs`, `RenameRequest.cs`, `README.md`.
- `Shared/Sync/RenamePlanner.cs` : validation des associations et projection dans le plan (utilise par RenameMapping, PreviewImport, ApplyImport).
- `Shared/Sync/PreviewStore.cs` : `Renames`, `PreviewVersion`.
- Modifie : `Features/Import/ApplyImport/ApplyImportHandler.cs` : application des renommages avant l'upsert.
- Frontend : `features/sync/RenameMappingPanel.vue`.

## Contrats

`PUT /api/imports/{previewId}/renames` (remplacement complet, liste vide = aucune association) :

```json
{ "items": [ { "fromObjectId": 42, "to": { "schema": "dd_sales", "name": "customer_v2" } } ] }
```

Reponse 200 : apercu complet recalcule (`previewVersion` incremente). Les elements concernes passent de `retired` + `added` a un element unique :

```json
{ "change": "renamed", "objectId": 42, "from": { "schema": "dd_sales", "name": "customer" },
  "schema": "dd_sales", "name": "customer_v2", "kind": "table", "annotated": true,
  "columns": { "kept": 8, "added": 1, "retired": 1 }, "relationsImpacted": 1, "changes": [] }
```

| Erreur | Code / `errors[]` |
|---|---|
| 400 `validation-failed` | `items[i].fromObjectId` `required`, `items[i].to` `required`, `too-many-renames` (> 500) |
| 400 `rename-not-supported-for-kind` | document `enriched-dictionary` |
| 404 | `preview-not-found` |
| 409 `rename-collision` | `errors[]` par element : `rename-source-not-found` (objet inconnu ou d'une autre source), `rename-source-not-absent` (objet ni retire ni retire par cet apercu), `rename-target-not-added` (cible absente du document ou deja connue), `rename-target-exists` (identite cible deja presente au catalogue, active ou retiree), `rename-duplicate-source`, `rename-duplicate-target` |

Apercu initial : aucun element `renamed` ; `diff.renameCandidates` = `{ "from": [objets retirables ou retires], "to": [objets ajoutes] }` sans appariement suggere.

`apply` : `counts.renamed` ; 409 `preview-stale` si la revision a change (R1) ; 409 `rename-collision` si une collision apparait au recalcul transactionnel (rollback complet).

## Donnees

Aucune migration. Le renommage met a jour `CatalogObjects.Schema`/`Name` de la ligne existante (meme `Id`) : index unique `(SourceId, Schema, Name)` garantissant l'absence de doublon.

## Regles

1. Aucun renommage n'est jamais deduit : sans association, l'ancien objet suit `RetirementPolicy` et le nouveau est `added` (ADR-0005).
2. Association valide si : document `technical-snapshot` ; source `fromObjectId` de la source cible et soit candidat au retrait dans cet apercu, soit deja `retired` ; cible presente dans le document et classee `added` ; identite cible absente du catalogue ; source et cible uniques dans la liste. Toutes les erreurs sont renvoyees ensemble ; aucune association partielle n'est enregistree.
3. Projection/application (transaction unique) :
   - la ligne source prend `Schema`, `Name` cibles, `Status = active`, `RetiredAt = null` ;
   - upsert technique depuis le document (US-21) : colonnes de meme nom conservees (meme `Id`, annotations conservees), nouvelles colonnes ajoutees, colonnes absentes retirees avec leurs annotations ;
   - annotations de l'objet (`Description`, `Domain`, `IsIgnored`, `AnnotationVersion`) inchangees ;
   - relations metier : references par `Id` conservees ; `RelationStatusService.Recompute` ; une paire sur une colonne retiree rend la relation orpheline (signalee dans `relationsImpacted`).
4. Les FK physiques sont celles du document (aucune reecriture manuelle).
5. Un renommage de type d'objet (`table` <-> `view`) est autorise avec le changement `kind-changed`.

## Frontend

`RenameMappingPanel.vue` (dans `ImportView.vue`, instantane technique uniquement) : deux listes *Objets disparus* / *Objets nouveaux*, association manuelle par selection, bouton *Verifier* (`PUT renames`) ; collisions affichees par ligne avec le code traduit ; l'element `renamed` remplace retrait + ajout dans le diff ; envoi de `previewVersion` a l'application.

## Tests

| Critere | Test |
|---|---|
| CA1 aucun renommage automatique | `RenameMappingTests.Similar_objects_are_listed_as_retired_and_added_not_renamed` (`customer` -> `customer_v2` memes colonnes : `retired` + `added`, aucun `renamed`, application sans association : deux objets distincts) ; `RenamePlannerTests.No_mapping_without_explicit_item`. |
| CA2 association sans collision rattache sans doublon ; collision bloque avec diagnostic | `RenameMappingTests.Confirmed_mapping_keeps_object_id_annotations_and_relations` (meme `Id`, description, domaine, annotations de colonnes conservees, relation toujours `valid`, un seul objet au catalogue) ; `RenameMappingTests.Mapping_to_existing_identity_returns_rename_collision` ; `RenameMappingTests.Duplicate_target_returns_rename_collision` ; `RenameMappingTests.Collision_writes_nothing` ; `RenameMappingTests.Retired_column_after_rename_orphans_relation`. |
| Bornes | `RenamePlannerTests` (theorie par code d'erreur) ; `RenameMappingTests.Enriched_document_rejects_renames` ; `RenameMappingTests.Already_retired_object_can_be_mapped`. |

## Hors perimetre

Renommage de colonne (une colonne renommee est retiree + ajoutee) ; suggestions de similarite ; historique des anciens noms ; fusion avec un objet deja present au catalogue.

## Questions ouvertes

- Associer un renommage de colonnes (paires ancienne/nouvelle colonne) pour conserver leurs annotations : non demande par la story, a confirmer pour un increment ulterieur.
- Une cible deja importee lors d'une synchronisation precedente ne peut plus etre associee (`rename-target-exists`) : faut-il une operation de fusion d'annotations hors import ?
