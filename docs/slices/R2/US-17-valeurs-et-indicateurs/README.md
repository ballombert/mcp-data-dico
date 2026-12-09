# US-17 - Decrire les valeurs et indicateurs

| Champ | Valeur |
|---|---|
| Increment | R2 - Dictionnaire maintenable |
| Statut | Terminee |
| Exigences | EF-07, EF-14. |
| Dependances | [US-16](../../R2/US-16-documenter-sens-metier/README.md) |
| Slice code | [`src/DataDico/Features/Catalog/Annotate`](../../../../src/DataDico/Features/Catalog/Annotate/README.md) |

## Documents

- [User story et criteres d'acceptation](./us.md)
- [Spec technique](./spec-technique.md)
- [Revue lead dev](./revue.md)

## Resume

En tant que referent metier, je veux expliquer les codes et signaler les objets a ignorer ou sensibles afin de guider les consommateurs.

## Cloture

Terminee le 2026-12-07. [Rapport de revue approuve](./revue.md).

## Livrable

- Enumerations ordonnees `{ value, label }` persistees sans introspection de donnees.
- Indicateurs `isSensitive` sur les colonnes et `isIgnored` sur les objets.
- Administration Vue conservant les objets ignores lisibles et editables ; leur exclusion MCP reste planifiee en R3.
- Validation des bornes, migrations SQLite et tests Vitest/.NET.
