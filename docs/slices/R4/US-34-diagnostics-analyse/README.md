# US-34 - Lire les diagnostics et les absences de plan

| Champ | Valeur |
|---|---|
| Increment | R4 - Analyse SQL |
| Statut | Bloquee |
| Blocage | R3 doit etre Terminee ; ADR-0011 et ADR-0017 doivent etre acceptees. |
| Exigences | EF-11, EF-12, EF-13. |
| Dependances | [US-32](../../R4/US-32-plan-estime-mysql/README.md), [US-33](../../R4/US-33-plan-estime-sqlserver/README.md), [US-27](../../R3/US-27-mcp-get-tables-context/README.md) |
| Slice code | [`src/DataDico/Features/Analysis/AnalyzeSql`](../../../../src/DataDico/Features/Analysis/AnalyzeSql/README.md) |

## Documents

- [User story et criteres d'acceptation](./us.md)
- [Spec technique](./spec-technique.md)
- [Revue lead dev](./revue.md)

## Resume

En tant que developpeur ou assistant IA, je veux un resultat structure afin de distinguer validation et obtention du plan.
