# Relations metier

Statut : **En developpement**

## Stories couvertes

- [US-18 - Ajouter une relation metier](../../../../../docs/slices/R2/US-18-relation-metier/us.md) :
  documenter une jointure implicite par des paires de colonnes ordonnees et une explication.
  Les relations restent strictement intra-source.

## Specifications

- [Specification technique US-18](../../../../../docs/slices/R2/US-18-relation-metier/spec-technique.md)
- [Architecture R2](../../../../../docs/slices/R2/ARCHITECTURE-R2.md)

## Fichiers principaux

- `BusinessRelationsEndpoints.cs` : routes HTTP et contrats d'erreur.
- `BusinessRelationsHandler.cs` : CRUD, doublons et concurrence optimiste.
- `RelationValidator.cs` : validation structurelle, appartenance des colonnes et source unique.
- `RelationRequest.cs`, `RelationResponse.cs` : contrats.
- `src/DataDico/Shared/Catalog/RelationStatusService.cs` : calcul `valid` / `orphaned`.
- `src/DataDico.Web/src/features/relations/` : panneau, formulaire et client HTTP.

## Endpoints

- `GET /api/relations`
- `GET /api/relations/{id}`
- `POST /api/relations`
- `PUT /api/relations/{id}` (`If-Match`)
- `DELETE /api/relations/{id}` (`If-Match`)

Les relations inter-sources sont hors perimetre et repondent `cross-source-relation`.
