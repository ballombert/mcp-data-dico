# Revue lead dev - US-24

**Date : 2026-12-07 — boucle 2 (réaffirmation)**

**Verdict : Approuvée.**

## Critères vérifiés

- CA1 : un instantané complet d'un premier schéma ne retire aucun objet d'un autre schéma ni d'une autre source.
- CA2 : extraction échouée/annulée ou instantané `complete=false` ne produit aucun retrait ; `absentNotRetired` et avertissements sont exposés.
- Les six conditions de `RetirementPolicy`, y compris exclusion du dictionnaire enrichi et des sources de renommage, sont testées.
- `ApplyImport` recalcule la décision dans sa transaction ; colonnes absentes d'un objet présent continuent d'être décrites comme retirées.
- Aucune migration ; contrat de périmètre ADR-0005 et opérations ADR-0010 conformes.

## Commandes exécutées

- `dotnet test DataDico.slnx` : succès, 286 tests ; 22 intégrations ignorées hors Docker.
- `npm --prefix src/DataDico.Web test -- --run` : succès, 12 fichiers / 26 tests.
- `docker compose build tests` : succès.
- `docker compose run --rm tests` : succès, 22 intégrations / 286 tests .NET.
- `dotnet ef migrations has-pending-model-changes --project src/DataDico` : aucune migration attendue.
- Validation des README R2 : 50 liens, 0 invalide.

Les tests de périmètre et de complétude échoueraient si une condition était omise de la politique de retrait.

## Constats bloquants

- Aucun.

## Constats non bloquants

- Aucun.

Le verdict du rapport précédent est maintenu. Le README reste `En revue`.
