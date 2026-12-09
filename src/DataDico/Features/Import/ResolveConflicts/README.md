# ResolveConflicts

Statut : **En developpement**.

## Stories couvertes

- **US-20 - Resoudre un conflit d'annotation** : afficher les versions locale et importee, conserver le local par defaut et appliquer uniquement les remplacements explicitement approuves.

Documents :
- [User story](../../../../../docs/slices/R2/US-20-resoudre-conflit-annotation/us.md)
- [Spec technique](../../../../../docs/slices/R2/US-20-resoudre-conflit-annotation/spec-technique.md)

## Fichiers principaux

- `ResolveConflictsEndpoints.cs` : API de consultation et de resolution.
- `ResolveConflictsHandler.cs` : pagination, validation et versionnement de l'apercu.
- `ResolutionRequest.cs` : contrat des choix de resolution.
- `../../../../Shared/Sync/AnnotationMerge.cs` et `RelationMerge.cs` : detection des conflits.

## Endpoints

- `GET /api/imports/{previewId}/conflicts`
- `PUT /api/imports/{previewId}/resolutions`
- `POST /api/imports/{previewId}/apply`
