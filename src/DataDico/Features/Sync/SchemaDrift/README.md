# SchemaDrift

Statut : **En developpement**.

## Stories couvertes

- **US-21 - Examiner la derive du schema** : visualiser les ecarts techniques avant application, sans perdre les annotations humaines.

Documents :
- [User story](../../../../../docs/slices/R2/US-21-derive-schema/us.md)
- [Spec technique](../../../../../docs/slices/R2/US-21-derive-schema/spec-technique.md)

## Fichiers principaux

- `SchemaDriftEndpoints.cs` : endpoint de consultation de l'apercu.
- `SchemaDriftHandler.cs` : filtres et pagination des changements.
- `../../../../Shared/Sync/CatalogDiff.cs` : calcul des changements structures.
- `../../Import/ApplyImport/ApplyImportHandler.cs` : application limitee aux champs techniques.
- `../../../DataDico.Web/src/features/sync/DriftDetails.vue` : detail technique frontend.

## Endpoints

- `GET /api/imports/{previewId}/changes`
- `POST /api/imports/preview`
- `POST /api/imports/{previewId}/apply`
