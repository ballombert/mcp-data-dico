# US-33 - Lire un plan estime SQL Server

| Champ | Valeur |
|---|---|
| Increment | R4 - Analyse SQL |
| Statut | Bloquee |
| Blocage | R3 doit etre Terminee ; ADR-0011 doit etre acceptee. |
| Exigences | EF-13. |
| Dependances | [US-31](../../R4/US-31-autoriser-plans/README.md) |
| Slice code | [`src/DataDico/Features/Analysis/EstimatedPlan`](../../../../src/DataDico/Features/Analysis/EstimatedPlan/README.md) |

## Documents

- [User story et criteres d'acceptation](./us.md)
- [Spec technique](./spec-technique.md)
- [Revue lead dev](./revue.md)

## Resume

En tant qu'analyste SQL, je veux comprendre le plan prevu par SQL Server afin d'examiner les operateurs et index.
