# Spec technique - US-08 - Extraire les metadonnees fideles

| Champ | Valeur |
|---|---|
| Story | [US-08](./us.md) |
| Increment | R1 |
| Statut | Prete |
| ADR | 0005, 0006, 0010 |
| Architecture commune | [ARCHITECTURE-R1](../ARCHITECTURE-R1.md) |
| Slice code | `src/DataDico/Features/Extraction/ExtractSchema` |

## Fichiers

- `Features/Extraction/ExtractSchema/ExtractSchemaEndpoints.cs`, `ExtractSchemaHandler.cs`.
- `Shared/Introspection/*/…Introspector.ExtractAsync(scope, progress, ct)` -> `SnapshotDocument`.
- `Shared/Introspection/SnapshotAssembler.cs` : assemble lignes plates (objets, colonnes, contraintes, index) en objets ordonnes.
- `Shared/Contract/SnapshotStore.cs` : ecriture `<data-dir>/snapshots/<operationId>.json` (fichier `.tmp` puis `File.Move`).

## Contrat

`POST /api/sources/{id}/extractions` `{ "schemas": ["dd_sales"] }` -> `202 { "operationId": "…" }` + `Location: /api/operations/{id}`. Erreurs : 400 (`schemas` vide, > 200, doublons), 404 source, 409 `source-not-configured`.

## Extraction

Requetes catalogue (voir ADR-0006), dans une seule connexion, ordonnees :

1. objets (tables `BASE TABLE`/`U`, vues `VIEW`/`V`) ; commentaire de vue MySQL `VIEW` ignore ;
2. colonnes ordonnees : type de base, type natif formate (`nvarchar(max)`, `decimal(10,2)`, `datetime2(7)`, type MySQL `COLUMN_TYPE`), longueur (`nvarchar`/`nchar` / 2, `-1` -> null + `max`), precision/echelle pour `decimal`/`numeric`, nullabilite, defaut, identite (`auto_increment` / `is_identity`), calcul (`VIRTUAL|STORED GENERATED` / `is_computed`) et expression, commentaire ;
3. PK et UK avec ordre des colonnes (`ORDINAL_POSITION` / `key_ordinal`) ;
4. FK avec paires ordonnees (`ORDINAL_POSITION` / `constraint_column_id`), schema/objet references, regles ON DELETE/UPDATE ;
5. index : unicite, primaire, type, filtre (SQL Server), colonnes ordonnees, descendantes, incluses, expressions (MySQL `EXPRESSION`).

Seules des requetes `SELECT` sur `information_schema` / `sys.*` sont emises. Progression rapportee par etape (`connecting`, `checking-scope`, `reading-objects`, `reading-columns`, `reading-constraints`, `reading-indexes`, `writing-snapshot`) avec compteurs.

Versions supportees : MySQL 8.0+, SQL Server 2017+.

## Tests

| Critere | Test |
|---|---|
| CA1 metadonnees attendues | Integration `MySqlExtractionTests.Extracts_expected_metadata`, `SqlServerExtractionTests.Extracts_expected_metadata` sur la base de test (types, dimensions, defaut, identite, calcul, commentaires, PK/UK/FK, index desc/inclus/filtre/fonctionnel, vue). |
| CA2 noms cites, homonymes, FK composite, sans ecriture | `Preserves_quoted_names_and_homonyms`, `Preserves_composite_fk_order` par moteur ; `Extraction_uses_only_catalog_queries` (compte lecteur sans droit `SELECT` sur les tables metier SQL Server / privilege limite : l'extraction reussit). |
| Assemblage | `SnapshotAssemblerTests` unitaires (ordre, composites, colonnes incluses). |
