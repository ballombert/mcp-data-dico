# Revue lead dev - US-17

**Date : 2026-12-07 — boucle 2**

**Verdict : Approuvée.**

## Critères vérifiés

- CA1 : couples valeur/libellé, ordre, sensibilité et persistance couverts sans lecture des valeurs sources.
- CA2 : un objet ignoré reste visible, lisible et éditable dans l'administration ; l'exclusion MCP reste explicitement hors périmètre R2.
- Bornes 500 valeurs, 200 caractères de valeur et 500 caractères de libellé, doublons ordinaux et chemins d'erreur vérifiés.
- `undocumented` tient compte aussi des indicateurs et énumérations de l'annotation.
- VSA, ADR-0008/0009, absence d'introspection, de journalisation du contenu et de secret exposé conformes.

## Commandes exécutées

- `dotnet test DataDico.slnx` : succès, 286 tests unitaires réussis ; 22 intégrations ignorées sans environnement DB.
- `npm --prefix src/DataDico.Web test -- --run` : succès, 12 fichiers / 26 tests réussis.
- `docker compose build tests` : succès, 0 erreur.
- `docker compose run --rm tests` : succès, 22 tests d'intégration et 286 tests .NET réussis.
- `dotnet ef migrations has-pending-model-changes --project src/DataDico` après `dotnet tool restore` : aucune migration manquante.
- Validation des liens des 9 README R2 : 50 liens locaux, 0 invalide.

Les tests de persistance et de bornes échoueraient si les propriétés JSON ou l'ordre des énumérations n'étaient pas conservés.

## Constats bloquants

- Aucun.

## Constats non bloquants

- Aucun.

Le README reste `En revue`.
