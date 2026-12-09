# MCP / SearchTables - US-26

Recherche les tables et vues visibles du catalogue, avec resumes bornes et pagination par curseur.

- Story : [US-26 - Rechercher des objets sans saturer le contexte](../../../../../docs/slices/R3/US-26-mcp-search-tables/us.md)
- Spec technique : [spec-technique.md](../../../../../docs/slices/R3/US-26-mcp-search-tables/spec-technique.md)

## Fichiers principaux

- `SearchTablesTool.cs` : declaration MCP, schema et annotations de securite.
- `SearchTablesHandler.cs` : validation, recherche SQL echappee et pagination keyset.
- `SearchTablesResult.cs` : DTO MCP en liste blanche.

## Endpoint / outil

- Outil MCP `search_tables`.
- Parametres optionnels : `query`, `datasource`, `schema`, `kind`, `limit`, `cursor`.
