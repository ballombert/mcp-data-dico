# US-30 - Distinguer les limites de validation

| Champ | Valeur |
|---|---|
| Increment | R4 - Analyse SQL |
| Statut | Bloquee |
| Blocage | R3 doit etre Terminee ; ADR-0011 et ADR-0017 doivent etre acceptees apres preuve de faisabilite. |
| Exigences | EF-12. |
| Dependances | [US-29](../../R4/US-29-valider-requete/README.md) |
| Slice code | [`src/DataDico/Features/Analysis/ValidateSql`](../../../../src/DataDico/Features/Analysis/ValidateSql/README.md) |

## Documents

- [User story et criteres d'acceptation](./us.md)
- [Spec technique](./spec-technique.md)
- [Revue lead dev](./revue.md)

## Resume

En tant que developpeur, je veux savoir quand le programme ne peut pas conclure afin de ne pas confondre silence et validation.
