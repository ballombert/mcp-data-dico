# ADR-0016 - Protection locale de l'endpoint MCP HTTP

- Statut : Proposee
- Date : 2026-12-07

## Contexte

L'ADR-0009 exige, pour toute methode non sure, un `Origin` absent ou de meme origine **et** l'en-tete `X-DataDico-Request: 1`. Les clients MCP Streamable HTTP (VS Code, autres assistants) envoient des `POST /mcp` sans cet en-tete applicatif et, n'etant pas des navigateurs, sans `Origin`. Appliquer l'ADR-0009 tel quel rendrait l'endpoint MCP HTTP (EF-01, EF-11, US-28) inutilisable. La specification MCP demande par ailleurs aux serveurs Streamable HTTP de valider `Origin` et de n'ecouter que sur loopback en local.

## Decision

Pour les chemins `/mcp` et `/mcp/*` uniquement, `LocalRequestGuard` applique :

1. adresse distante non loopback -> 403 (inchange) ;
2. `Host` autre que `localhost`, `127.0.0.1`, `[::1]` (avec ou sans port) -> 400 (inchange, anti DNS rebinding) ;
3. `Origin` present : accepte seulement s'il vaut `http://localhost:<port>`, `http://127.0.0.1:<port>` ou `http://[::1]:<port>` avec le port d'ecoute ; toute autre valeur, y compris `null`, -> 403. `Origin` absent -> accepte ;
4. `X-DataDico-Request` **n'est pas exige** ;
5. `POST` sans `Content-Type` `application/json` (parametres de media autorises) -> 415 : un formulaire ou `fetch` intersite "simple" (sans preflight) ne peut pas atteindre le traitement MCP ;
6. aucune politique CORS n'est activee (inchange) : un navigateur intersite ne peut pas lire de reponse ni envoyer de requete preflightee.

L'endpoint est en mode sans etat (`HttpServerSessionMode.Stateless`, pas de SSE herite). Les outils MCP exposes sont en lecture seule (`ReadOnly = true`). Les autres routes conservent integralement l'ADR-0009.

## Consequences

- Un processus local quelconque peut appeler les outils MCP en lecture : meme hypothese de confiance que l'ADR-0009 (poste et utilisateurs locaux de confiance ; localhost n'est pas une authentification).
- Les navigateurs envoient toujours `Origin` sur un `POST` intersite : la regle 3 bloque la CSRF ; la regle 5 est une defense supplementaire.
- L'ajout d'un outil MCP en ecriture, ou l'exposition hors loopback, exigera un nouvel ADR (authentification).
- Le repli SPA de `serve` (US-02) exclut le prefixe `/mcp`.
