# Renommages - En developpement

## Stories couvertes

- **US-23 - Associer un renommage explicitement** : rattache manuellement une nouvelle identite technique a une ligne existante, sans inference, tout en conservant identite, annotations et relations compatibles.

## Specifications

- [US-23](../../../../../docs/slices/R2/US-23-associer-renommage/us.md)
- [Specification technique](../../../../../docs/slices/R2/US-23-associer-renommage/spec-technique.md)

## Fichiers principaux

- `RenameMappingEndpoints.cs` et `RenameMappingHandler.cs` : remplacement atomique des associations d'un apercu.
- `RenameRequest.cs` : contrat de requete.
- `../../Shared/Sync/RenamePlanner.cs` : validation, candidats et projection des renommages.
- `../../Import/ApplyImport/ApplyImportHandler.cs` : application transactionnelle.
- `../../../DataDico.Web/src/features/sync/RenameMappingPanel.vue` : saisie manuelle des associations.

## Endpoints

- `PUT /api/imports/{previewId}/renames`
- `POST /api/imports/preview`
- `POST /api/imports/{previewId}/apply`
