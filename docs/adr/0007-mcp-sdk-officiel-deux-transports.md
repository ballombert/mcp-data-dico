# ADR-0007 - MCP via SDK officiel, stdio et Streamable HTTP

- Statut : Acceptee (implementation en R3)
- Date : 2026-12-07

## Decision

- Packages `ModelContextProtocol` et `ModelContextProtocol.AspNetCore`.
- Outils declares dans la slice qui les porte (`[McpServerToolType]`), enregistres une seule fois pour les deux transports.
- HTTP : `MapMcp("/mcp")` dans `serve`, derriere la meme protection locale que l'API.
- stdio : `datadico mcp stdio`, journaux sur stderr uniquement.
- Reponses bornees et paginees ; jamais de secret ; objets ignores/retires exclus.

## Consequences

Avant R3, aucun outil MCP n'est expose ni annonce.
