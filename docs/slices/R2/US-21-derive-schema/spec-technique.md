# Spec technique - US-21 - Examiner la derive du schema

| Champ | Valeur |
|---|---|
| Story | [US-21](./us.md) |
| Increment | R2 |
| Statut | Prete |
| ADR | 0003, 0004, 0005, 0010, 0015 (Proposee) |
| Architecture commune | [ARCHITECTURE-R2](../ARCHITECTURE-R2.md) |
| Slice code | `src/DataDico/Features/Sync/SchemaDrift` |

## Fichiers

- `Features/Sync/SchemaDrift/SchemaDriftEndpoints.cs`, `SchemaDriftHandler.cs` (filtrage/pagination des changements de l'apercu), `README.md`.
- `Shared/Sync/CatalogDiff.cs` (ex `Features/Import/ImportDiff.cs`) : ajoute les changements structures `changes[]` et l'indicateur `annotated`.
- Modifie : `Features/Import/ApplyImport/ApplyImportHandler.cs` : l'upsert technique n'ecrit que les champs techniques et `NativeComment` (liste blanche explicite de proprietes).
- Frontend : `features/sync/DriftDetails.vue`, integre a `features/import/DiffTable.vue`.

## Contrats

Chaque element `modified` de `diff.items` (R1) conserve `details` (chaines R1) et ajoute :

```json
"annotated": true,
"changes": [
  { "code": "column-added", "column": "status", "before": null, "after": "varchar(1) not null", "annotated": false },
  { "code": "column-type-changed", "column": "amount", "before": "decimal(10,2)", "after": "decimal(12,2)", "annotated": true },
  { "code": "column-comment-changed", "column": "amount", "before": "Montant", "after": "Montant TTC", "annotated": true },
  { "code": "comment-changed", "before": "Commandes", "after": null, "annotated": true }
]
```

Codes : objet `kind-changed`, `comment-changed`, `primary-key-changed`, `unique-constraint-added|removed|changed`, `foreign-key-added|removed|changed`, `index-added|removed|changed` ; colonne `column-added`, `column-retired`, `column-reactivated`, `column-type-changed` (`nativeType`), `column-nullability-changed`, `column-default-changed`, `column-identity-changed`, `column-computed-changed`, `column-comment-changed`, `column-ordinal-changed`. `before`/`after` bornes a 500 caracteres (`truncated: true`). `annotated` : annotation humaine non vide sur l'objet ou la colonne concernee.

`GET /api/imports/{previewId}/changes?change=added,modified,retired,reactivated,renamed&code=&schema=&annotatedOnly=false&page=1&pageSize=25` -> 200 `{ items, total, page, pageSize, previewVersion }` (pas de troncature silencieuse au-dela des 500 elements de l'apercu) ; 404 `preview-not-found` ; 400 pagination ou code inconnu.

## Donnees

Aucune migration. Pas de changement du contrat JSON (lecture d'un `technical-snapshot` 1.0 ou 1.1).

## Regles

1. L'apercu (US-11) calcule les changements sans connexion source ni ecriture ; l'endpoint `changes` ne fait que lire l'apercu stocke.
2. Comparaison colonne a colonne par nom ordinal ; type compare sur `nativeType` (et `dataType`, `maxLength`, `precision`, `scale`) ; commentaire natif compare a l'exact (null different de vide).
3. Application : les proprietes ecrites par l'import technique sont limitees a `Kind`, `NativeComment`, `PrimaryKeyJson`, `UniqueConstraintsJson`, `ForeignKeysJson`, `IndexesJson`, `Status`, `RetiredAt`, `UpdatedAt` (objets) et attributs techniques, `NativeComment`, `Ordinal`, `Status`, `RetiredAt` (colonnes). `Description`, `DescriptionStatus`, `Domain`, `IsIgnored`, `IsSensitive`, `EnumValues`, `AnnotationVersion`, `AnnotatedAt` ne sont jamais ecrits.
4. Les relations metier touchees par une colonne retiree sont recalculees (US-22).

## Frontend

`DriftDetails.vue` : pour chaque objet modifie, tableau *Changement / Colonne / Avant / Apres* avec badge *Annote* ; filtre *Seulement les elements annotes* ; pagination serveur. Le bouton *Appliquer* reste dans `ImportView.vue`.

## Tests

| Critere | Test |
|---|---|
| CA1 nouvelle colonne, type modifie, commentaire natif change affiches avant application | `SchemaDriftTests.Preview_lists_added_column_type_change_and_native_comment_change` (codes, avant/apres) ; `SchemaDriftTests.Preview_writes_nothing` (empreinte SQLite, `ThrowingIntrospector`) ; `CatalogDiffTests.Structured_changes` (theorie par code). |
| CA2 annotations conservees, nouvelles metadonnees visibles apres application | `SchemaDriftTests.Apply_keeps_annotations_and_shows_new_technical_metadata` (objet et colonnes annotes ; apres application : nouveau type, nouveau commentaire natif, annotation et `annotationVersion` identiques) ; `SchemaDriftTests.Annotated_flag_marks_impacted_items`. |
| Bornes | `SchemaDriftTests.Changes_endpoint_pages_beyond_500_items` ; `SchemaDriftTests.Long_default_value_is_truncated_with_flag`. |

## Hors perimetre

Historique des derives appliquees ; notification automatique ; extraction declenchee par la synchronisation (l'utilisateur extrait puis importe).
