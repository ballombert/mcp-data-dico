# ResolveConflicts

Statut : **En developpement**.

## Stories couvertes

- **US-20 - Resoudre un conflit d'annotation** : afficher les versions locale et importee, conserver le local par defaut et appliquer uniquement les remplacements explicitement approuves.
- **US-45 - Filtrer les tableaux** : filtrer globalement les conflits par cible et choix avant pagination, sans perdre les choix des lignes masquees.
- **US-46 - Trier les tableaux** : trier globalement les conflits par cible ou choix avec un departage stable par identifiant.

Documents :
- [User story](../../../../../docs/slices/R2/US-20-resoudre-conflit-annotation/us.md)
- [Spec technique](../../../../../docs/slices/R2/US-20-resoudre-conflit-annotation/spec-technique.md)
- [US-45](../../../../../docs/slices/R6/US-45-filtrer-tableaux/us.md) · [Spec technique](../../../../../docs/slices/R6/US-45-filtrer-tableaux/spec-technique.md)
- [US-46](../../../../../docs/slices/R6/US-46-trier-tableaux/us.md) · [Spec technique](../../../../../docs/slices/R6/US-46-trier-tableaux/spec-technique.md)

## Fichiers principaux

- `ResolveConflictsEndpoints.cs` : API de consultation et de resolution.
- `ResolveConflictsHandler.cs` : filtres cible/choix, tri global avant pagination, validation et versionnement de l'apercu.
- `ResolutionRequest.cs` : contrat des choix de resolution.
- `../../../../Shared/Sync/AnnotationMerge.cs` et `RelationMerge.cs` : detection des conflits.

## Endpoints

- `GET /api/imports/{previewId}/conflicts`
- `PUT /api/imports/{previewId}/resolutions`
- `POST /api/imports/{previewId}/apply`

Le tri utilise la comparaison ordinale insensible a la casse (accents distincts), puis l'identifiant stable du conflit. Les actions « Tout conserver » et « Tout remplacer » restent globales a l'apercu, indépendamment des filtres et pages. La pagination accepte 1 a 500 lignes (50 par defaut), la recherche cible est bornee a 200 caracteres et la resolution explicite est bornee par `MaxResolutions` (5 000 par defaut). Le magasin conserve au plus 20 apercus pendant 30 minutes.

La resolution accepte `previewVersion` facultatif pour les clients existants ; lorsqu'il est fourni, une version obsolete est refusee avec `409 preview-changed`. L'interface R6 le fournit et bloque les choix si l'apercu a change pendant la lecture des pages.
