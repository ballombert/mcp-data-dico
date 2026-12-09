# Catalog/BrowseCatalog - US-15

Rechercher (nom, schema, commentaire), filtrer et paginer le catalogue ; lire un objet avec colonnes, cles, FK sortantes et entrantes, index.

## Documentation

- US-15 story : [us.md](../../../../../docs/slices/R1/US-15-rechercher-catalogue/us.md)
- US-15 spec technique : [spec-technique.md](../../../../../docs/slices/R1/US-15-rechercher-catalogue/spec-technique.md)
- US-15 index slice : [README.md](../../../../../docs/slices/R1/US-15-rechercher-catalogue/README.md)
- R6 filtres et tris : [architecture](../../../../../docs/slices/R6/ARCHITECTURE-R6.md)

## Endpoints

- `GET /api/catalog/search`
- `GET /api/catalog/schemas`
- `GET /api/catalog/objects/{id}`

La recherche conserve le filtre exact `schema` et accepte aussi `schemaContains` pour une sous-chaine litterale. `q` et `schemaContains` ignorent la casse Unicode sans ignorer les accents. Les parametres facultatifs `sort=object|source|kind|columns` et `direction=asc|desc` trient avant pagination ; sans tri explicite, l'ordre existant est conserve. Une direction sans champ ou une valeur non reconnue est refusee.

## Fichiers

- `BrowseCatalogEndpoints.cs` : routes
- `SearchCatalogHandler.cs` : recherche, filtres (`all`, `undocumented`, `retired`, `cleared`, `ignored`) et tri
- `GetObjectHandler.cs` : detail d'un objet

## Interface

- `src/DataDico.Web/src/features/catalog/` : CatalogView.vue, ObjectView.vue

## Tests

- [DataDico.Tests/Catalog/BrowseCatalogTests.cs](../../../../../tests/DataDico.Tests/Catalog/BrowseCatalogTests.cs)
- [DataDico.Tests/Import/ResolveSourceTests.cs](../../../../../tests/DataDico.Tests/Import/ResolveSourceTests.cs) (ReimportTests)
