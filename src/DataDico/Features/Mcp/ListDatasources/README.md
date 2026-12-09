# MCP / ListDatasources - US-25

Liste les sources du catalogue sans exposer les champs de connexion ni les details des objets.

- Story : [US-25 - Decouvrir les sources par MCP](../../../../../docs/slices/R3/US-25-mcp-list-datasources/us.md)
- Spec technique : [spec-technique.md](../../../../../docs/slices/R3/US-25-mcp-list-datasources/spec-technique.md)

## Fichiers principaux

- `ListDatasourcesTool.cs` : declaration MCP et annotations de securite.
- `ListDatasourcesHandler.cs` : pagination par curseur et agregats du catalogue visible.
- `ListDatasourcesResult.cs` : DTO MCP en liste blanche.

## Endpoint / outil

- Outil MCP `list_datasources`.
- Parametres optionnels : `limit`, `cursor`.
