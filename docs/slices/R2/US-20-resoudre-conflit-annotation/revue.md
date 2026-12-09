# Revue lead dev - US-20

**Date : 2026-12-07 — boucle 2**

**Verdict : Approuvée.**

## Critères vérifiés

- CA1 : versions locale/importée visibles, `keep-local` par défaut, comparaisons ordonnées des champs et énumérations.
- CA2 : seul un remplacement explicite est appliqué ; `previewVersion` et empreinte catalogue protègent contre les changements concurrents.
- Correction boucle 1 résolue : `AnnotationMerge.Compare` construit un `AnnotationState` complet et n'emploie plus `DescriptionStatus` seul pour décider du vide.
- `ApplyImport` appelle cette classification pour source, objet et colonne ; aucune annotation non vide ne devient un ajout automatique.
- Le test HTTP `Non_description_annotations_are_kept_without_explicit_replacement` vérifie domaine/ignoré/sensible/énumérations, deux conflits et conservation locale après application sans choix.
- Transactions, rollback, `BEGIN IMMEDIATE`, annulation, TTL/verrou d'aperçu et ADR-0010/0015 conformes.

## Commandes exécutées

- `dotnet test DataDico.slnx` : succès, 286 unitaires ; 22 intégrations ignorées hors Docker.
- `npm --prefix src/DataDico.Web test -- --run` : succès, 12 fichiers / 26 tests.
- `docker compose build tests` : succès, 0 erreur.
- `docker compose run --rm tests` : succès, 22 intégrations et 286 tests .NET.
- `dotnet tool restore && dotnet ef migrations has-pending-model-changes --project src/DataDico` : aucune migration attendue.
- Validation des README R2 : 50 liens locaux, 0 invalide.

Le test HTTP compterait 0 conflit et écraserait les champs locaux avec l'ancienne classification.

## Constats bloquants

- Aucun.

## Constats non bloquants

- Aucun.

Le README reste `En revue`.
