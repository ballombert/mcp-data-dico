# US-04 - Executer le programme comme service

| Champ | Valeur |
|---|---|
| Increment | R5 - Exploitation durable |
| Statut | Bloquee |
| Blocage | R3/R4 doivent etre Terminees avant le passage de R5 en developpement. |
| Exigences | EF-01, EF-15. |
| Dependances | [US-01](../../R1/US-01-executable-autonome/README.md), [US-28](../../R3/US-28-mcp-http/README.md) |
| Slice code | [`src/DataDico/Features/Hosting/ServiceMode`](../../../../src/DataDico/Features/Hosting/ServiceMode/README.md) |

## Documents

- [User story et criteres d'acceptation](./us.md)
- [Spec technique](./spec-technique.md)
- [Revue lead dev](./revue.md)

## Resume

En tant qu'administrateur, je veux confier le programme au gestionnaire natif afin de le conserver actif sans session de terminal.
