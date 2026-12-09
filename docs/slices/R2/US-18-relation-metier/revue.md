# Revue lead dev - US-18

**Date : 2026-12-07 — boucle 2**

**Verdict : Approuvée.**

## Critères vérifiés

- CA1 : relations métier, ordre des paires et explication persistés et distincts des clés étrangères physiques.
- CA2 : paires incomplètes, colonnes étrangères à l'objet, objets/colonnes retirés et erreurs indexées rejetés sans écriture.
- Correction boucle 1 résolue : signature persistée par `BusinessRelationEntity.UpdateSignature`, index unique `(SourceId, Signature)` configuré et migration `20261208003026_R2RelationSignature` ajoutée. L'échec de contrainte est converti en `409 relation-duplicate`.
- Le test `Concurrent_duplicate_relations_allow_only_one_creation` force deux créations simultanées : une seule réussite `201`, une réponse `409`, une ligne persistée.
- Bornes, ETag, annulation, statut orphelin et transaction vérifiés ; requêtes EF paramétrées, aucune introspection de source.
- Les relations inter-sources restent exclues et couvertes par `cross-source-relation`.

## Commandes exécutées

- `dotnet test DataDico.slnx` : succès, 286 unitaires ; 22 intégrations ignorées hors environnement DB.
- `npm --prefix src/DataDico.Web test -- --run` : succès, 12 fichiers / 26 tests.
- `docker compose build tests` : succès, 0 erreur.
- `docker compose run --rm tests` : succès, 22 intégrations / 286 tests .NET.
- `dotnet tool restore && dotnet ef migrations has-pending-model-changes --project src/DataDico` : modèle à jour avec la migration R2 de signature.
- Validation des liens des README R2 : 50 liens, 0 invalide.

Le test concurrent échouerait sans l'unicité atomique introduite par la migration.

## Constats bloquants

- Aucun.

## Constats non bloquants

- Aucun.

Le README reste `En revue`.
