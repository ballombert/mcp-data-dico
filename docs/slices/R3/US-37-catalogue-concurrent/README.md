# US-37 - Partager le catalogue sans perte concurrente

| Champ | Valeur |
|---|---|
| Increment | R3 - Contexte MCP |
| Statut | En developpement |
| Exigences | EF-07, EF-15. |
| Dependances | [US-28](../../R3/US-28-mcp-http/README.md), [US-16](../../R2/US-16-documenter-sens-metier/README.md) |
| Slice code | [`src/DataDico/Shared/Catalog`](../../../../src/DataDico/Shared/Catalog/README.md) |

## Documents

- [User story et criteres d'acceptation](./us.md)
- [Spec technique](./spec-technique.md)
- [Revue lead dev](./revue.md)

## Resume

En tant qu'utilisateur, je veux editer dans Vue tout en consultant par MCP afin de ne pas maintenir plusieurs copies divergentes.
