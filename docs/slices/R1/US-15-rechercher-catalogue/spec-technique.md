# Spec technique - US-15 - Rechercher et lire le catalogue

| Champ | Valeur |
|---|---|
| Story | [US-15](./us.md) |
| Increment | R1 |
| Statut | Prete |
| ADR | 0003, 0004 |
| Architecture commune | [ARCHITECTURE-R1](../ARCHITECTURE-R1.md) |
| Slice code | `src/DataDico/Features/Catalog/BrowseCatalog` |

## Fichiers

- `Features/Catalog/BrowseCatalog/BrowseCatalogEndpoints.cs`, `SearchCatalogHandler.cs`, `GetObjectHandler.cs`.
- Frontend : `features/catalog/CatalogView.vue` (recherche, filtres, pagination), `ObjectView.vue` (colonnes, PK/UK, FK sortantes et entrantes, index).

## Contrats

`GET /api/catalog/search?q=&sourceId=&schema=&kind=table|view&filter=all|undocumented|retired&page=1&pageSize=25`

- `q` : 0..200 caracteres, recherche `LIKE` insensible a la casse ASCII (caracteres `%`, `_`, `\` echappes) sur `Schema`, `Name`, `NativeComment`.
- `filter` : `all` (actifs, defaut), `undocumented` (actifs sans commentaire ; etendu aux annotations en R2), `retired`.
- Tri : source, schema, nom. `pageSize` 1..100 sinon `400`.
- Reponse : `{ items: [{ id, sourceId, sourceName, schema, name, qualifiedName, kind, status, summary (200 car.), columnCount }], total, page, pageSize }`.

`GET /api/catalog/schemas?sourceId=` -> `[{ sourceId, schema, objectCount }]` (navigation).

`GET /api/catalog/objects/{id}` -> objet complet : colonnes actives ordonnees (et colonnes retirees separees), `primaryKey`, `uniqueConstraints`, `foreignKeys` (avec `referencedObjectId` si present au catalogue), `referencedBy` (FK d'autres objets de la source vers celui-ci), `indexes`. 404 `object-not-found`.

## Tests

| Critere | Test |
|---|---|
| CA1 recherche hors ligne puis detail | `BrowseCatalogTests.Search_then_get_object_returns_structure` (catalogue importe depuis fichier, aucune source configuree). |
| CA2 noms qualifies, filtres, bornes | `BrowseCatalogTests.Homonyms_are_qualified` ; `Undocumented_filter` ; `Paging_reports_total_without_silent_loss` (60 objets, 3 pages) ; `Like_wildcards_are_escaped` ; `Invalid_page_size_returns_400`. |
