# ADR-0006 - Introspection par catalogues systeme

- Statut : Acceptee
- Date : 2026-12-07

## Contexte

La spec initiale proposait `DatabaseSchemaReader`. Seuls MySQL et SQL Server sont dans le perimetre, et nous avons besoin d'informations precises (ordre des composants, index descendants, colonnes incluses, visibilite/permissions).

## Decision

- Interface partagee `ISchemaIntrospector` (test de connexion, liste des schemas, extraction) avec deux implementations.
- MySQL : `MySqlConnector`, requetes `information_schema` (TABLES, COLUMNS, TABLE_CONSTRAINTS, KEY_COLUMN_USAGE, REFERENTIAL_CONSTRAINTS, STATISTICS). Les schemas MySQL sont les bases.
- SQL Server : `Microsoft.Data.SqlClient`, vues `sys.*` (objects, columns, types, key_constraints, foreign_keys, indexes, index_columns, extended_properties `MS_Description`). Les schemas sont ceux de la base de la source.
- Uniquement des `SELECT` sur les catalogues systeme ; jamais de lecture des tables metier.
- Completude : SQL Server exige `VIEW DEFINITION` sur chaque schema (ou la base) ; MySQL exige un privilege `SELECT` global ou sur le schema. Sinon l'instantane est produit avec `complete=false` et un avertissement.
- Delai par commande (30 s par defaut) et annulation propagee.

## Consequences

- Pas de dependance tierce d'abstraction ; chaque requete est testee en integration sur le moteur reel.
- L'ajout d'un moteur passe par une nouvelle implementation et un ADR.
