# Catalog / Annotate

## Stories couvertes

- **US-16 - Documenter le sens metier** : annotations humaines versionnees, separees des commentaires natifs, pour sources, objets et colonnes. Voir [us.md](../../../../../docs/slices/R2/US-16-documenter-sens-metier/us.md) et [spec-technique.md](../../../../../docs/slices/R2/US-16-documenter-sens-metier/spec-technique.md).
- **US-17 - Decrire les valeurs et indicateurs** : sensibilite, enumerations ordonnees et indicateur d'objet ignore. Voir [us.md](../../../../../docs/slices/R2/US-17-valeurs-et-indicateurs/us.md) et [spec-technique.md](../../../../../docs/slices/R2/US-17-valeurs-et-indicateurs/spec-technique.md).

## Fichiers principaux

- `AnnotateEndpoints.cs` : contrats HTTP.
- `AnnotateHandler.cs` : lecture et ecriture avec concurrence optimiste.
- `AnnotationValidator.cs`, `AnnotationRequests.cs`, `AnnotationResponses.cs`.

## Endpoints

- `GET/PUT /api/catalog/sources/{id}/annotation`
- `GET/PUT /api/catalog/objects/{id}/annotation`
- `GET/PUT /api/catalog/columns/{id}/annotation`
