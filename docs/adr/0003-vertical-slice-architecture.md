# ADR-0003 - Vertical Slice Architecture

- Statut : Acceptee
- Date : 2026-12-07

## Contexte

Le backlog est decoupe en 38 user stories livrees par increments. Une architecture en couches (Core/Infrastructure/Api) disperse chaque story dans plusieurs projets et rend la revue par story difficile.

## Decision

- Le code est organise par fonctionnalite : `src/DataDico/Features/<Domaine>/<Slice>/`.
- Une slice contient tout ce qui lui est propre : endpoint(s) Minimal API, handler, requetes/reponses, validation, et a partir de R3 ses outils MCP.
- Chaque dossier de slice contient un `README.md` qui resume la ou les user stories couvertes et renvoie vers `docs/slices/<increment>/<US>/` (us.md, spec-technique.md).
- Le code partage est limite a `src/DataDico/Shared/` : catalogue SQLite (DbContext, entites), contrat JSON, connecteurs d'introspection, securite, operations, erreurs. Il n'y entre que du code utilise par au moins deux slices.
- Pas de mediateur generique (MediatR) : un endpoint appelle directement le handler de sa slice.
- Une slice n'appelle pas le handler d'une autre slice ; elle passe par un service partage si la logique est commune.
- Le frontend suit le meme decoupage : `src/DataDico.Web/src/features/<domaine>/`.
- Les tests reprennent le decoupage : `tests/DataDico.Tests/Features/<Domaine>/<Slice>Tests.cs`.

## Consequences

- Une story se revoit dans un dossier principal et ses tests.
- Un peu de duplication entre slices est acceptee plutot qu'une abstraction prematuree.
- Le plan initial (projets Core/Infrastructure separes) est remplace par cette organisation.
