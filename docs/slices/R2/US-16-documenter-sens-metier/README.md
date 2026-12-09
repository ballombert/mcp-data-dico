# US-16 - Documenter le sens metier

| Champ | Valeur |
|---|---|
| Increment | R2 - Dictionnaire maintenable |
| Statut | Terminee |
| Exigences | EF-06, EF-07. |
| Dependances | [US-15](../../R1/US-15-rechercher-catalogue/README.md) |
| Slice code | [`src/DataDico/Features/Catalog/Annotate`](../../../../src/DataDico/Features/Catalog/Annotate/README.md) |

## Documents

- [User story et criteres d'acceptation](./us.md)
- [Spec technique](./spec-technique.md)
- [Revue lead dev](./revue.md)

## Resume

En tant que referent metier, je veux decrire sources, objets et colonnes afin d'expliquer leur utilisation.

## Cloture

Terminee le 2026-12-07. [Rapport de revue approuve](./revue.md).

## Livrable

- API versionnee `GET/PUT` pour les annotations de sources, objets et colonnes.
- Recherche et filtres fondes sur le statut humain `undocumented`, `documented` ou `cleared`.
- Interface d'edition Vue avec commentaires natifs en lecture seule et gestion explicite des conflits ETag.
- Migration SQLite `R2Annotations` et tests unitaires Vitest/.NET.

Les relations metier inter-sources restent hors perimetre.
