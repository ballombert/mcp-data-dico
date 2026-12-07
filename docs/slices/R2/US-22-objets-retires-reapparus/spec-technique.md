# Spec technique - US-22 - Gerer les objets retires et reapparus

| Champ | Valeur |
|---|---|
| Story | [US-22](./us.md) |
| Increment | R2 |
| Statut | Prete |
| ADR | 0004, 0005, 0010, 0015 (Proposee) |
| Architecture commune | [ARCHITECTURE-R2](../ARCHITECTURE-R2.md) |
| Slice code | `src/DataDico/Features/Sync/RetiredObjects` |

## Fichiers

- `Features/Sync/RetiredObjects/README.md` : regles de retrait/reactivation (slice sans endpoint propre, comme US-14).
- `Shared/Sync/RetirementPolicy.cs` : objets a retirer / reactiver (utilise par PreviewImport et ApplyImport).
- `Shared/Sync/ImportPlanner.cs` : section `relations.impacted` (projection des statuts apres application).
- `Shared/Catalog/RelationStatusService.cs` (US-18).
- Modifies : `Features/Import/ApplyImport/ApplyImportHandler.cs` (recalcul des relations avant commit) ; `Features/Catalog/BrowseCatalog/GetObjectHandler.cs` (objet retire : `status`, `retiredAt`, annotations, relations avec statut) ; `Features/Relations/BusinessRelations` (`status=orphaned` deja filtrable).
- Frontend : `features/sync/RetirementSummary.vue`.

## Contrats

Apercu d'un `technical-snapshot` (extension R1) :

```json
"retirement": { "applied": true, "reason": null, "absentNotRetired": 0, "warnings": [] },
"relations": {
  "impacted": [
    { "id": "…", "key": "9a1e…", "name": "commande-client", "before": "valid", "after": "orphaned",
      "reasons": ["to-object-retired"] },
    { "id": "…", "key": "77b2…", "name": "ligne-produit", "before": "orphaned", "after": "valid", "reasons": [] }
  ], "truncated": false }
```

Elements `retired` / `reactivated` de `diff.items` : `annotated` (bool) et `relationCount`.

Resultat d'application (R1 etendu) : `counts.retired`, `counts.reactivated`, `counts.relationsOrphaned`, `counts.relationsRevalidated`.

Lecture : `GET /api/catalog/search?filter=retired` (R1) affiche les objets retires avec `descriptionStatus` ; `GET /api/catalog/objects/{id}` d'un objet retire renvoie ses annotations ; `GET /api/relations?status=orphaned&sourceId=` liste les relations a corriger.

## Donnees

Aucune migration supplementaire : `Status`, `RetiredAt` (R1), `BusinessRelations.Status`, `OrphanReasonsJson` (R2).

## Regles

1. Retrait (`RetirementPolicy`, conditions completes dans US-24) : `Status = retired`, `RetiredAt = now` ; colonnes inchangees ; annotations jamais modifiees ; l'objet n'est jamais supprime.
2. Reactivation : objet `retired` de meme identite ordinale `(SourceId, Schema, Name)` present dans le document -> `Status = active`, `RetiredAt = null`, upsert technique (colonnes absentes retirees, colonnes revenues reactivees) ; annotations de l'objet et des colonnes conservees telles quelles (meme ligne).
3. Dans la meme transaction, avant commit : `RelationStatusService.Recompute` pour toutes les relations dont un objet ou une colonne a change de statut. Une relation n'est `valid` qu'apres cette revalidation ; aucune lecture ne peut observer un objet reactive avec une relation non recalculee (transaction unique).
4. Une relation orpheline reste lisible, modifiable (US-18) et exportee (US-19) ; elle redevient `valid` automatiquement si ses objets et colonnes redeviennent actifs.
5. L'apercu projette les statuts de relations sans ecrire (`relations.impacted`).

## Frontend

`RetirementSummary.vue` (dans `ImportView.vue`) : objets a retirer / reactiver avec badge *Annote*, relations devenant orphelines ou revalidees ; `CatalogView.vue` filtre *Retires* ; `ObjectView.vue` bandeau *Objet retire le …, documentation conservee* ; `RelationsPanel.vue` badge *Orpheline*.

## Tests

| Critere | Test |
|---|---|
| CA1 objet absent d'un instantane complet : retire, annotations conservees, relations orphelines signalees | `RetiredObjectsTests.Absent_object_is_retired_with_annotations_kept` (annotations objet et colonnes, `annotationVersion` inchangee) ; `RetiredObjectsTests.Relations_of_retired_object_become_orphaned_and_are_previewed` (apercu `impacted` puis statut `orphaned`, raisons) ; `RetiredObjectsTests.Retired_column_orphans_relation`. |
| CA2 objet reapparu : actif avec annotations, relations revalidees avant exposition | `RetiredObjectsTests.Reappeared_object_is_reactivated_with_annotations` ; `RetiredObjectsTests.Relations_are_revalidated_in_same_transaction` (intercepteur EF verifiant qu'au commit aucune relation `orphaned` ne reference uniquement des objets/colonnes actifs) ; `RetiredObjectsTests.Relation_stays_orphaned_if_column_still_missing`. |
| Unitaires | `RetirementPolicyTests` (retrait, reactivation, non-retrait de l'objet renomme) ; `RelationStatusServiceTests` (US-18). |

## Hors perimetre

Suppression physique d'objets retires ; purge ; retrait manuel ; limitation par perimetre detaillee (US-24).
