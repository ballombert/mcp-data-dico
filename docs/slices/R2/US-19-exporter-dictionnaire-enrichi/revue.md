# Revue lead dev - US-19

**Date : 2026-12-07 — boucle 2**

**Verdict : Approuvée.**

## Critères vérifiés

- CA1 : aller-retour du dictionnaire enrichi 1.1, objets actifs/retirés, annotations et relations ordonnées couverts.
- CA2 : relations reconstruites avec d'autres identifiants internes ; aucun identifiant SQLite, champ de connexion ou secret exporté.
- Contrat JSON ADR-0005 vérifié par le schéma 1.1, les exemples enrichis, la validation 1.0/1.1 et les tests d'import/export.
- Correction boucle 1 résolue : les `null` dans `columnPairs` et `enumValues` sont rejetés par des erreurs indexées, avec réponses HTTP `400 invalid-document`.
- Correction boucle 1 résolue : `SnapshotNormalizer` applique le même `Trim` que l'API aux descriptions, domaines et libellés ; le validateur contrôle les bornes après trim. Le test `Annotation_whitespace_and_boundaries_match_http_annotation_rules` vérifie rejet des espaces et persistance canonique à 4000/100/500.
- Export cohérent en lecture seule, sans accès source ; import et recalcul de relations transactionnels ; relations inter-sources absentes du contrat.

## Commandes exécutées

- `dotnet test DataDico.slnx` : succès, 286 tests unitaires ; 22 intégrations ignorées hors Docker.
- `npm --prefix src/DataDico.Web test -- --run` : succès, 12 fichiers / 26 tests.
- `docker compose build tests` : succès, 0 erreur.
- `docker compose run --rm tests` : succès, 22 intégrations et 286 tests .NET.
- `dotnet tool restore && dotnet ef migrations has-pending-model-changes --project src/DataDico` : aucune migration attendue pour US-19.
- Validation des README R2 : 50 liens locaux valides. Schéma et exemples 1.1 présents.

Les tests `null` échoueraient par exception sur le validateur précédent ; le test de normalisation échouerait sur les chaînes non trimées.

## Constats bloquants

- Aucun.

## Constats non bloquants

- Aucun.

Le README reste `En revue`.
