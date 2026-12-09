# Retraits et réapparitions — En développement

## Stories couvertes

- **US-22 — Gérer les objets retirés et réapparus** : conserve la documentation lors d'un retrait logique et réactive l'identité existante lors d'une réapparition, avec recalcul transactionnel des relations métier.
- **US-24 — Limiter les retraits au bon périmètre** : bloque les retraits en instantané incomplet ou dictionnaire enrichi, limite la source et les schémas couverts, et signale les absences sans preuve de retrait ainsi que les schémas vidés.

## Spécifications

- [US-22](../../../../../docs/slices/R2/US-22-objets-retires-reapparus/us.md)
- [Spécification technique](../../../../../docs/slices/R2/US-22-objets-retires-reapparus/spec-technique.md)
- [US-24](../../../../../docs/slices/R2/US-24-retraits-perimetre/us.md)
- [Spécification technique US-24](../../../../../docs/slices/R2/US-24-retraits-perimetre/spec-technique.md)

## Fichiers principaux

- `Shared/Sync/RetirementPolicy.cs` : décision de retrait, conservation ou réactivation, avec périmètre de source et de schéma.
- `Shared/Sync/CatalogDiff.cs` : comptage `absentNotRetired` et avertissements de complétude / schéma vidé.
- `Shared/Sync/ImportPlanner.cs` : projection des relations devenant orphelines ou valides.
- `Shared/Catalog/RelationStatusService.cs` : recalcul effectif dans la transaction d'import.
- `Features/Import/PreviewImport/PreviewImportHandler.cs` : résumé de retrait dans l'aperçu.
- `Features/Import/ApplyImport/ApplyImportHandler.cs` : application atomique et compteurs.
- `features/sync/RetirementSummary.vue` : résumé, motif de non-retrait et alertes `schema-emptied`.

## Endpoints

Cette slice n'expose aucun endpoint propre. Elle enrichit :

- `POST /api/imports/preview`
- `POST /api/imports/{previewId}/apply`
- `GET /api/catalog/search?filter=retired`
- `GET /api/catalog/objects/{id}`
- `GET /api/relations?status=orphaned`
