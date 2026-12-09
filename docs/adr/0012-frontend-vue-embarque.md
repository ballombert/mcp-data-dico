# ADR-0012 - Frontend Vue embarque

- Statut : Remplacee par ADR-0018
- Date : 2026-12-07

## Decision

- Vue 3 + TypeScript + Vite + vue-router, sans bibliotheque de composants ; CSS simple.
- Dossier `src/DataDico.Web`, organise par `src/features/<domaine>/`.
- `npm run build` produit `src/DataDico/wwwroot/` ; ces fichiers sont embarques comme ressources (`Microsoft.Extensions.FileProviders.Embedded`) et servis par l'hote avec repli SPA sur `index.html`.
- Client HTTP unique ajoutant `X-DataDico-Request: 1` et traduisant les erreurs `ProblemDetails`.
- Tests unitaires de composants/clients avec Vitest.

## Consequences

Le binaire publie ne depend d'aucun serveur Node.js ; Node n'est requis qu'au build.
