# Revue lead dev - US-23

**Date : 2026-12-07 — boucle 2 (réaffirmation)**

**Verdict : Approuvée.**

## Critères vérifiés

- CA1 : aucune inférence ni association automatique ; ancien absent et nouveau similaire restent `retired` + `added`.
- CA2 : association manuelle conserve l'identifiant, les annotations, les colonnes compatibles et les références métier sans doublon.
- Toutes les collisions sont diagnostiquées, recalculées sous transaction et suivies d'un rollback sans écriture partielle.
- Borne 500, source cible, cible ajoutée, unicité source/cible et interdiction pour `enriched-dictionary` vérifiées.
- Index unique SQLite `(SourceId, Schema, Name)`, annulation, `previewVersion`, ADR-0005/0010/0015 conformes.
- Relations inter-sources restent hors décision et aucun mécanisme de renommage inter-source n'a été introduit.

## Commandes exécutées

- `dotnet test DataDico.slnx` : succès, 286 tests ; 22 intégrations ignorées hors Docker.
- `npm --prefix src/DataDico.Web test -- --run` : succès, 12 fichiers / 26 tests.
- `docker compose build tests` : succès.
- `docker compose run --rm tests` : succès, 22 intégrations / 286 tests .NET.
- `dotnet ef migrations has-pending-model-changes --project src/DataDico` : aucune migration attendue.
- Validation des README R2 : 50 liens, 0 invalide.

Les tests comparant identifiant/annotations et nombre d'objets échoueraient en cas d'ajout au lieu de renommage, et les tests de collision échoueraient en cas d'écriture partielle.

## Constats bloquants

- Aucun.

## Constats non bloquants

- Aucun.

Le verdict du rapport précédent est maintenu ; le sens avant/après US-21 est maintenant corrigé et n'altère pas US-23. Le README reste `En revue`.
