# SchemaDrift

Statut : **En developpement**.

## Stories couvertes

- **US-21 - Examiner la derive du schema** : visualiser les ecarts techniques avant application, sans perdre les annotations humaines.
- **US-45 - Filtrer les tableaux** : filtrer le diff et les changements structures sur l'ensemble conserve dans l'apercu avant pagination.
- **US-46 - Trier les tableaux** : trier globalement les objets et lignes de derive, avec des departages stables et pagination sans perte.

Documents :
- [User story](../../../../../docs/slices/R2/US-21-derive-schema/us.md)
- [Spec technique](../../../../../docs/slices/R2/US-21-derive-schema/spec-technique.md)
- [US-45](../../../../../docs/slices/R6/US-45-filtrer-tableaux/us.md) · [Spec technique](../../../../../docs/slices/R6/US-45-filtrer-tableaux/spec-technique.md)
- [US-46](../../../../../docs/slices/R6/US-46-trier-tableaux/us.md) · [Spec technique](../../../../../docs/slices/R6/US-46-trier-tableaux/spec-technique.md)

## Fichiers principaux

- `SchemaDriftEndpoints.cs` : endpoint de consultation de l'apercu.
- `SchemaDriftHandler.cs` : filtres et tris globaux avant pagination des changements et lignes de derive.
- `../../../../Shared/Sync/CatalogDiff.cs` : calcul des changements structures.
- `../../Import/ApplyImport/ApplyImportHandler.cs` : application limitee aux champs techniques.
- `../../../DataDico.Web/src/features/sync/DriftDetails.vue` : detail technique frontend.

## Endpoints

- `GET /api/imports/{previewId}/changes`
- `GET /api/imports/{previewId}/changes/rows`
- `POST /api/imports/preview`
- `POST /api/imports/{previewId}/apply`

Le tri est ordinal, insensible a la casse et sensible aux accents ; les identites ordinale `(schema, nom)` (puis colonne/code/valeurs pour les lignes detaillees) departagent les egalites. Les endpoints pagines acceptent 1 a 500 lignes (25 par defaut) et les recherches textuelles au plus 200 caracteres. La limite existante de 500 elements concerne le resume renvoye dans l'apercu ; les endpoints pagines interrogent le diff complet conserve en memoire. Le magasin conserve au plus 20 apercus pendant 30 minutes ; un apercu expire ou evince retourne `404 preview-not-found`.
