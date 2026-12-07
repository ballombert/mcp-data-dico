# Spec technique - US-07 - Choisir le perimetre d'extraction

| Champ | Valeur |
|---|---|
| Story | [US-07](./us.md) |
| Increment | R1 |
| Statut | Prete |
| ADR | 0006 |
| Architecture commune | [ARCHITECTURE-R1](../ARCHITECTURE-R1.md) |
| Slice code | `src/DataDico/Features/Sources/ListSchemas` |

## Fichiers

- `Features/Sources/ListSchemas/ListSchemasEndpoints.cs`.
- `ISchemaIntrospector.ListSchemasAsync` (MySQL : `information_schema.SCHEMATA` hors `mysql`, `information_schema`, `performance_schema`, `sys` ; SQL Server : `sys.schemas` hors `sys`, `INFORMATION_SCHEMA`, `guest` et `schema_id >= 16384`).
- `ISchemaIntrospector.CheckCompletenessAsync(schema)` :
  - SQL Server : `HAS_PERMS_BY_NAME(@schema, 'SCHEMA', 'VIEW DEFINITION') = 1`.
  - MySQL : privilege `SELECT` dans `USER_PRIVILEGES` (global) ou `SCHEMA_PRIVILEGES` pour le schema exact (motif LIKE avec `%` ou `_` non echappe = non prouve) pour le `GRANTEE` courant.
- Frontend : `features/sources/ScopePicker.vue` (cases a cocher, indicateur de completude, bouton *Extraire*).

## Contrat

`GET /api/sources/{id}/schemas` -> 200 `{ "schemas": [{ "name": "dd_sales", "completenessProven": true }] }` ; erreurs source -> `502` ProblemDetails avec `code` = categorie.

## Regles

- Le perimetre choisi est envoye a `POST /api/sources/{id}/extractions` (US-08) et inscrit dans `scope.schemas` de l'instantane.
- Un schema demande absent de la liste visible fait echouer l'extraction : categorie `schema-inaccessible`, aucun instantane.
- Un schema visible dont la completude n'est pas prouvee donne un instantane `complete=false` avec l'avertissement `completeness-not-proven:<schema>`.

## Tests

| Critere | Test |
|---|---|
| CA1 perimetre affiche puis inscrit | `ListSchemasTests.Returns_visible_schemas_with_completeness` (API, factice) ; `ExtractSchemaTests.Snapshot_scope_matches_requested_schemas`. |
| CA2 schema inaccessible | Integration : `MySqlIntrospectorTests.Limited_user_cannot_extract_invisible_schema`, `SqlServerIntrospectorTests.Limited_user_cannot_extract_invisible_schema` ; `..._partial_grant_marks_snapshot_incomplete`. |
