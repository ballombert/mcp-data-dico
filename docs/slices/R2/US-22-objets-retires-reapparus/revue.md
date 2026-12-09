# Revue lead dev - US-22

**Date : 2026-12-07 — boucle 2 (réaffirmation)**

**Verdict : Approuvée.**

## Critères vérifiés

- CA1 : absence dans un instantané complet du périmètre -> retrait sans suppression ; annotations objet/colonnes et versions conservées.
- Les relations touchées deviennent orphelines avec raisons projetées dans l'aperçu puis persistées à l'application.
- CA2 : réapparition de la même identité -> objet actif, annotations conservées et relations revalidées.
- Recalcul relationnel effectué dans la transaction avant commit ; l'intercepteur de test empêche une exposition incohérente.
- Politique centralisée, pas de migration, annulation/transaction/ADR-0010/0015 conformes.

## Commandes exécutées

- `dotnet test DataDico.slnx` : succès, 286 tests ; 22 intégrations ignorées hors Docker.
- `npm --prefix src/DataDico.Web test -- --run` : succès, 12 fichiers / 26 tests.
- `docker compose build tests` : succès.
- `docker compose run --rm tests` : succès, 22 intégrations / 286 tests .NET.
- `dotnet ef migrations has-pending-model-changes --project src/DataDico` : aucune migration attendue.
- Validation des README R2 : 50 liens, 0 invalide.

Les tests de conservation d'annotation et de revalidation transactionnelle échoueraient si le retrait supprimait la ligne ou si le commit précédait le recalcul.

## Constats bloquants

- Aucun.

## Constats non bloquants

- Aucun.

Le verdict du rapport précédent est maintenu. Le README reste `En revue`.
