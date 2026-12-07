# Spec technique - US-19 - Transporter le dictionnaire enrichi

| Champ | Valeur |
|---|---|
| Story | [US-19](./us.md) |
| Increment | R2 |
| Statut | Prete |
| ADR | 0004, 0005, 0008, 0010, 0015 (Proposee) |
| Architecture commune | [ARCHITECTURE-R2](../ARCHITECTURE-R2.md) |
| Slice code | `src/DataDico/Features/Export/ExportDictionary` |

## Fichiers

- `Features/Export/ExportDictionary/ExportDictionaryEndpoints.cs`, `ExportDictionaryHandler.cs` (lecture catalogue -> `DictionaryDocument`), `README.md`.
- `Shared/Contract/DictionaryDocument.cs` : types 1.1 (`annotation`, `status`, `relations`) ; `SnapshotJson` (memes options).
- `Shared/Contract/SnapshotValidator.cs` : accepte `1.0`/`1.1`, `enriched-dictionary` (>= 1.1), nouveaux codes (architecture).
- `Shared/Sync/RelationMerge.cs`, `ImportPlanner.cs` : creation des objets/annotations/relations d'un dictionnaire enrichi (import).
- Modifies : `Features/Import/PreviewImport` (resume `annotations`, `relations`) et `Features/Import/ApplyImport` (ecriture des annotations et relations) - appels aux services `Shared/Sync`.
- `docs/contracts/datadico-1.1.schema.json`, `docs/contracts/examples/enriched-mysql.json`, `enriched-sqlserver.json`.

## Contrats

`GET /api/sources/{id}/dictionary` -> 200 `application/json`, `Content-Disposition: attachment; filename="datadico-dict-<libelle-normalise>-<yyyyMMdd-HHmmss>.json"` ; 404 `source-not-found` ; 409 `export-limit-exceeded` si plus de 50 000 objets, 5 000 colonnes par objet ou 20 000 relations (le document serait refuse a l'import).

Document : voir [contrat 1.1](../ARCHITECTURE-R2.md#contrat-json-11-enriched-dictionary). Contenu :

- `source` : `key`, `displayName`, `engine`, `database`, `serverVersion` (dernier connu, sinon `null`), `annotation`.
- `scope.schemas` : schemas distincts des objets exportes ; `scope.complete = false` (le catalogue ne prouve pas la completude de la source) ; `extractedAt = null`, `exportedAt` = maintenant.
- `objects` : tous les objets de la source, actifs et retires (`status`), tri `(schema, name)` ordinal ; colonnes actives et retirees par `ordinal` ; parties techniques 1.0 ; `annotation` si non vide.
- `relations` : toutes les relations de la source (valides et orphelines) avec `key`, `status`, references portables `from`/`to` `{schema, name}` et `columnPairs` par nom dans l'ordre.

Apercu d'import d'un dictionnaire enrichi (`POST /api/imports/preview`, R1 etendu) : `document.kind = enriched-dictionary` et sections

```json
"annotations": { "added": 120, "unchanged": 0, "conflicts": 0, "targetMissing": 0, "items": [], "truncated": false },
"relations": { "added": 4, "unchanged": 0, "conflicts": 0, "orphaned": 0, "items": [], "truncated": false },
"retirement": { "applied": false, "reason": "enriched-dictionary", "absentNotRetired": 0 }
```

## Donnees

Aucune migration supplementaire. Le JSON n'exporte aucun identifiant SQLite (`Id`, `ObjectId`, `ColumnId`), ni `AnnotationVersion`, `AnnotatedAt`, `Revision`, ni champ de connexion (`host`, `port`, `username`, `secretRef`, `encrypt`, `trustServerCertificate`).

## Regles

Export :

1. Lecture dans une transaction de lecture unique (instantane coherent WAL), `AsNoTracking` ; aucune ecriture ; aucun acces source.
2. Les references de relation sont traduites `ObjectId/ColumnId -> (schema, name, column)`.
3. Serialisation en flux (`Utf8JsonWriter` vers la reponse) pour borner la memoire.

Import d'un dictionnaire enrichi (plan `Shared/Sync`, voir architecture) :

1. Validation : references de relation resolues dans le document (`dangling-relation-reference`), colonnes appartenant aux objets (`relation-column-not-in-object`), cles de relation uniques, limites.
2. Resolution de la source par `source.key` / alias / creation / association (US-13 inchange).
3. Objets absents : crees avec technique, `status` (`retired` -> `RetiredAt = exportedAt`) et annotations ; colonnes idem.
4. Objets presents : partie technique inchangee (ecarts listes `technical-mismatch`) ; annotations fusionnees par `AnnotationMerge` (local vide -> ajoute ; egal -> inchange ; different -> conflit, US-20).
5. Relations : correspondance par `key`, sinon par signature `(from, to, paires)` ; inconnues -> creees avec la meme `key`, les identifiants internes etant resolus par identite portable apres creation des objets dans la meme transaction ; statut recalcule par `RelationStatusService`.
6. Aucune reactivation ni retrait. `Revision++` si au moins une ecriture.

## Frontend

- `features/export/ExportDictionaryButton.vue` dans `SourcesView.vue` et `CatalogView.vue` (source selectionnee) : *Exporter le dictionnaire enrichi*.
- `features/import/ImportView.vue` : affiche le type de document et les compteurs annotations/relations.

## Securite

ADR-0008 : export sans champ de connexion ni secret ; test par sentinelle. Le contenu exporte n'est pas journalise.

## Tests

| Critere | Test |
|---|---|
| CA1 aller-retour vers un catalogue vide conserve tout | `ExportDictionaryTests.Export_then_import_into_empty_catalog_preserves_everything` (deux `DataDicoFactory` ; comparaison par identite portable : structure, descriptions et statuts, domaines, enumerations ordonnees, `isSensitive`, `isIgnored`, objets retires, relations valides et orphelines avec paires ordonnees) ; `ExportDictionaryTests.Reexport_after_import_is_equivalent` (documents egaux hors `exportedAt`). |
| CA2 liens reconstruits avec des identifiants internes differents, sans secret | `ExportDictionaryTests.Relations_are_rebuilt_with_different_internal_ids` (destination pre-remplie d'une autre source pour decaler les identifiants ; relations pointent les bons objets/colonnes) ; `ExportDictionaryTests.Export_contains_no_internal_ids_connection_fields_or_secret` (secret sentinelle via environnement, recherche dans le fichier et les journaux). |
| Lecture seule | `ExportDictionaryTests.Export_does_not_change_catalog` (empreinte SQLite) ; `ExportDictionaryTests.Export_never_calls_introspector`. |
| Contrat | `ContractSchemaTests.Enriched_examples_are_valid` ; `SnapshotValidatorTests.Enriched` (theorie par nouveau code) ; `SnapshotValidatorTests.Snapshot_1_0_still_accepted` ; `SnapshotValidatorTests.Enriched_with_1_0_is_unsupported_kind`. |
| Import sur catalogue existant | `EnrichedImportTests.Existing_object_technical_part_is_not_overwritten` ; `EnrichedImportTests.Enriched_import_never_retires_or_reactivates` ; `EnrichedImportTests.Annotation_for_missing_column_is_reported_target_missing`. |

## Hors perimetre

Export multi-sources ; export partiel par schema ; import fusionnant deux sources ; signature du document.
