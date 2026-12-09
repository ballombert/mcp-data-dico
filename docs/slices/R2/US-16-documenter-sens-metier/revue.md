# Revue lead dev - US-16

**Date : 2026-12-07 — boucle 2**

**Verdict : Approuvée.**

## Critères vérifiés

- CA1 : descriptions et domaines humains persistés séparément du commentaire natif ; effacement sans réutilisation du texte ancien.
- CA2 : recherche, filtres et affichage suivent immédiatement l'état humain.
- Correction boucle 1 résolue : `undocumented` exige désormais l'absence de toute annotation humaine (`description`, domaine, indicateur ignoré). Le test HTTP `Undocumented_filter_excludes_annotations_without_description` couvre les objets annotés uniquement par domaine ou `isIgnored`.
- Concurrence ETag, transitions invalides, bornes, annulation et code de slice conformes à `us.md`, `spec-technique.md`, ADR-0005/0009/0010/0015.
- VSA respectée ; usage de `Shared/Catalog/Annotations` justifié par le partage avec recherche, export et synchronisation. Aucune requête SQL construite, aucun secret exposé.

## Commandes exécutées

- `dotnet test DataDico.slnx` : succès, 286 tests unitaires réussis ; 22 tests d'intégration ignorés sans moteurs locaux.
- `npm --prefix src/DataDico.Web test -- --run` : succès, 12 fichiers / 26 tests réussis.
- `docker compose build tests` : succès, 0 erreur (1 avertissement nullable dans un test).
- `docker compose run --rm tests` : succès, 22 tests d'intégration et 286 tests .NET réussis.
- `dotnet tool restore && dotnet ef migrations has-pending-model-changes --project src/DataDico` : succès, aucune différence de modèle.
- Validation automatique des liens locaux des README R2 : 50 liens, 0 lien invalide.

Le test de filtre échouerait avec l'ancien filtre borné au seul `DescriptionStatus`.

## Constats bloquants

- Aucun.

## Constats non bloquants

- Aucun.

Le README reste `En revue`.
