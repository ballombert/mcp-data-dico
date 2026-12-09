# MCP / GetTablesContext - US-27

Fournit le contexte technique cible des seuls objets selectionnes, avec les indisponibilites et limites explicites.

- Story : [US-27 - Obtenir un contexte cible](../../../../../docs/slices/R3/US-27-mcp-get-tables-context/us.md)
- Spec technique : [spec-technique.md](../../../../../docs/slices/R3/US-27-mcp-get-tables-context/spec-technique.md)

## Fichiers principaux

- `GetTablesContextTool.cs` : declaration de l'outil MCP.
- `GetTablesContextHandler.cs` : resolution, lecture coherente et assemblage du contexte.
- `ContextSizeBudget.cs` : respect du budget UTF-8 de la reponse, avec references ordinales explicites pour les diagnostics trop volumineux.
- `GetTablesContextResult.cs` : DTO MCP en liste blanche.

## Endpoint / outil

- Outil MCP `get_tables_context`.
- Parametres : `datasource`, `tables`, `includeIndexes` (optionnel, `false` par defaut).
