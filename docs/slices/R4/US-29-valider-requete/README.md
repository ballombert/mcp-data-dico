# US-29 - Valider une requete dans son dialecte

| Champ | Valeur |
|---|---|
| Increment | R4 - Analyse SQL |
| Statut | Bloquee |
| Blocage | R3 doit etre Terminee ; ADR-0011 et ADR-0017 doivent etre acceptees apres preuve de faisabilite. |
| Exigences | EF-12. |
| Dependances | [US-15](../../R1/US-15-rechercher-catalogue/README.md) |
| Slice code | [`src/DataDico/Features/Analysis/ValidateSql`](../../../../src/DataDico/Features/Analysis/ValidateSql/README.md) |

## Documents

- [User story et criteres d'acceptation](./us.md)
- [Spec technique](./spec-technique.md)
- [Revue lead dev](./revue.md)

## Resume

En tant que developpeur, je veux verifier une requete contre le catalogue afin de reperer les references invalides sans execution.
