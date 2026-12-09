# Revue lead dev - US-21

**Date : 2026-12-07 — boucle 2**

**Verdict : Approuvée.**

## Critères vérifiés

- CA1 : changements de colonne/type/commentaire natif et de l'objet sont structurés, paginés et exposés avant application.
- Correction boucle 1 résolue : `kind-changed` et `comment-changed` utilisent l'ordre catalogue courant (`before`) puis document entrant (`after`).
- Le test `Preview_lists_added_column_type_change_and_native_comment_change` vérifie désormais exactement les deux orientations objet : `view -> table` et ancien commentaire -> nouveau commentaire.
- CA2 : application limitée à la liste blanche technique ; descriptions, domaine, indicateurs, énumérations, versions et dates humaines restent inchangés.
- Aucun accès source, aucune écriture pendant l'aperçu, troncature et pagination au-delà de 500 vérifiées.
- VSA, contrat JSON ADR-0005, opérations/TTL ADR-0010 et annotation versionnée ADR-0015 conformes.

## Commandes exécutées

- `dotnet test DataDico.slnx` : succès, 286 unitaires ; 22 intégrations ignorées hors Docker.
- `npm --prefix src/DataDico.Web test -- --run` : succès, 12 fichiers / 26 tests.
- `docker compose build tests` : succès, 0 erreur (un avertissement nullable existant dans `SchemaDriftTests`).
- `docker compose run --rm tests` : succès, 22 intégrations / 286 tests .NET.
- `dotnet tool restore && dotnet ef migrations has-pending-model-changes --project src/DataDico` : aucune migration attendue.
- Validation des README R2 : 50 liens locaux, 0 invalide.

Les assertions avant/après échoueraient avec l'orientation précédente.

## Constats bloquants

- Aucun.

## Constats non bloquants

- Aucun.

Le README reste `En revue`.
