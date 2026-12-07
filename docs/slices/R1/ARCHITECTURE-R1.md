# Architecture technique commune - R1 Schema portable

Statut : Prete. ADR appliques : 0002 a 0010, 0012, 0013. Les specs techniques des stories R1 referencent ce document au lieu de le repeter.

## Arborescence

```text
DataDico.slnx
docker-compose.yml
src/DataDico/                       hote ASP.NET Core (executable)
  Program.cs                        delegue a Features/Hosting/Startup
  Shared/
    Catalog/                        CatalogDbContext, entites, migrations, CatalogMigrator
    Contract/                       SnapshotDocument, SnapshotJson, SnapshotValidator
    Introspection/                  ISchemaIntrospector, MySql/, SqlServer/, SourceError
    Secrets/                        SecretResolver
    Security/                       LocalRequestGuard, CorrelationMiddleware
    Operations/                     OperationRegistry
    Http/                           ApiProblem (ProblemDetails + code + correlationId)
  Features/<Domaine>/<Slice>/       endpoints + handler + README.md
src/DataDico.Web/                   Vue 3 + Vite ; build -> src/DataDico/wwwroot
tests/DataDico.Tests/               unitaires + API (WebApplicationFactory, SQLite temporaire)
tests/DataDico.IntegrationTests/    connecteurs MySQL/SQL Server reels (Docker)
tests/Dockerfile
```

## Conventions

- Une slice expose `public static class <Slice>Endpoints { public static IEndpointRouteBuilder Map<Slice>(this IEndpointRouteBuilder app) }` ; l'hote appelle chaque `Map...`.
- Les handlers sont des classes `sealed` enregistrees en scoped ; pas de mediateur.
- Les erreurs sont renvoyees en `application/problem+json` : `type` = `https://datadico.local/errors/<code>`, `title`, `status`, extensions `code`, `correlationId`, et `errors` (liste `{path, code, message}`) pour la validation.
- `correlationId` : en-tete `X-Correlation-Id` genere par requete ou repris de l'operation.
- JSON : camelCase, enums en chaine kebab-case.
- Les requetes SQL vers les sources sont toujours parametrees ; les listes de schemas utilisent des parametres `@s0..@sn` (max 200 schemas).

## Modele SQLite (migration `Initial`)

| Table | Colonnes principales | Contraintes |
|---|---|---|
| `Sources` | Id (Guid), Key (texte), DisplayName, Description, Engine (`mysql`/`sqlserver`), Host, Port, Database, Username, SecretRef, Encrypt, TrustServerCertificate, Revision (long), CreatedAt, UpdatedAt, LastImportedAt | Key unique |
| `SourceAliases` | Id, SourceId, ExternalKey | ExternalKey unique |
| `CatalogObjects` | Id, SourceId, Schema, Name, Kind (`table`/`view`), NativeComment, Status (`active`/`retired`), RetiredAt, PrimaryKeyJson, UniqueConstraintsJson, ForeignKeysJson, IndexesJson, UpdatedAt | (SourceId, Schema, Name) unique, comparaison BINARY |
| `CatalogColumns` | Id, ObjectId, Name, Ordinal, DataType, NativeType, MaxLength (long), Precision, Scale, IsNullable, DefaultValue, IsIdentity, IsComputed, ComputedExpression, NativeComment, Status | (ObjectId, Name) unique |

Une colonne disparue est marquee `retired`, jamais supprimee (cible des annotations R2).

## Contrat JSON 1.0 (`technical-snapshot`)

```json
{
  "formatVersion": "1.0",
  "kind": "technical-snapshot",
  "generator": { "name": "DataDico", "version": "0.1.0" },
  "extractedAt": "2026-12-07T21:00:00Z",
  "source": { "key": "3f6c...", "displayName": "CRM", "engine": "mysql", "database": null, "serverVersion": "8.4.3" },
  "scope": { "schemas": ["dd_sales"], "complete": true, "warnings": [] },
  "objects": [{
    "schema": "dd_sales", "name": "order_line", "kind": "table", "comment": "Lignes",
    "columns": [{ "name": "order_id", "ordinal": 1, "dataType": "int", "nativeType": "int", "maxLength": null,
                  "precision": null, "scale": null, "isNullable": false, "defaultValue": null,
                  "isIdentity": false, "isComputed": false, "computedExpression": null, "comment": null }],
    "primaryKey": { "name": "PRIMARY", "columns": ["order_id", "line_no"] },
    "uniqueConstraints": [],
    "foreignKeys": [{ "name": "fk_line_order", "columns": ["order_id"], "referencedSchema": "dd_sales",
                      "referencedObject": "orders", "referencedColumns": ["id"], "onDelete": "CASCADE", "onUpdate": "NO ACTION" }],
    "indexes": [{ "name": "ix_x", "isUnique": false, "isPrimaryKey": false, "type": "BTREE", "filter": null,
                  "columns": [{ "name": "sku", "expression": null, "isDescending": true, "isIncluded": false }] }]
  }]
}
```

JSON Schema : `docs/contracts/datadico-snapshot-1.0.schema.json`.

## Limites (options `DataDico:Limits`, verifiees aux bornes)

| Limite | Defaut |
|---|---|
| Taille d'un fichier importe | 50 Mo |
| Objets par document | 50 000 |
| Colonnes par objet | 5 000 |
| Schemas par extraction | 200 |
| Apercus d'import simultanes / TTL | 20 / 30 min |
| Elements de diff detailles renvoyes | 500 (`truncated: true` au-dela) |
| Taille de page catalogue | 1..100 (defaut 25) |
| Delai de connexion / commande / extraction | 10 s / 30 s / 10 min |
| Operations terminees conservees | 100 |

## Categories d'erreur source (`SourceErrorCategory`)

`not-configured`, `secret-missing`, `unreachable`, `authentication-failed`, `database-unavailable`, `insufficient-permissions`, `schema-inaccessible`, `timeout`, `cancelled`, `unexpected`. Chaque categorie a un message francais fixe ; le message brut du pilote n'est jamais renvoye ; seul le numero d'erreur pilote est expose (`providerErrorCode`).

## API R1

| Methode | Route | Slice |
|---|---|---|
| GET | `/api/health` | Hosting/Startup |
| GET, POST | `/api/sources` | Sources/DeclareSource |
| GET, PUT | `/api/sources/{id}` | Sources/DeclareSource |
| POST | `/api/sources/{id}/test` | Sources/TestConnection |
| GET | `/api/sources/{id}/schemas` | Sources/ListSchemas |
| POST | `/api/sources/{id}/extractions` | Extraction/ExtractSchema |
| GET | `/api/operations`, `/api/operations/{id}` | Operations/TrackOperation |
| POST | `/api/operations/{id}/cancel` | Operations/TrackOperation |
| GET | `/api/operations/{id}/snapshot` | Extraction/ExportSnapshot |
| POST | `/api/imports/preview` | Import/PreviewImport (+ Import/ResolveSource) |
| DELETE | `/api/imports/{previewId}` | Import/PreviewImport |
| POST | `/api/imports/{previewId}/apply` | Import/ApplyImport |
| GET | `/api/catalog/search`, `/api/catalog/schemas`, `/api/catalog/objects/{id}` | Catalog/BrowseCatalog |

## Frontend

`src/DataDico.Web/src/` : `api/client.ts` (en-tete `X-DataDico-Request: 1`, `ApiError` depuis ProblemDetails), `router.ts`, `features/sources`, `features/operations`, `features/import`, `features/catalog`. Aucune fonctionnalite R2-R5 n'est affichee.

## Strategie de test

- `tests/DataDico.Tests` : xUnit ; `DataDicoFactory` (WebApplicationFactory) avec repertoire de donnees temporaire ; introspecteur factice injectable pour les tests API.
- `tests/DataDico.IntegrationTests` : fixtures `MySqlFixture`, `SqlServerFixture` creant bases et comptes de test via compte admin (variables `DATADICO_TEST_MYSQL`, `DATADICO_TEST_MSSQL`) ; sans variable, tests marques ignores.
- `src/DataDico.Web` : Vitest.
- Reference : `docker compose run --rm tests`.
