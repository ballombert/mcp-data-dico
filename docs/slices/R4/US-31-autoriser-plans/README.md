# US-31 - Autoriser explicitement les plans

| Champ | Valeur |
|---|---|
| Increment | R4 - Analyse SQL |
| Statut | Bloquee |
| Blocage | R3 doit etre Terminee ; ADR-0011 doit etre acceptee. |
| Exigences | EF-02, EF-13. |
| Dependances | [US-29](../../R4/US-29-valider-requete/README.md) |
| Slice code | [`src/DataDico/Features/Analysis/PlanSettings`](../../../../src/DataDico/Features/Analysis/PlanSettings/README.md) |

## Documents

- [User story et criteres d'acceptation](./us.md)
- [Spec technique](./spec-technique.md)
- [Revue lead dev](./revue.md)

## Resume

En tant qu'administrateur, je veux activer les plans par source afin de controler les acces supplementaires a la base.
