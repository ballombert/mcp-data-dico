# Spec technique - US-25 - Decouvrir les sources par MCP

| Champ | Valeur |
|---|---|
| Story | [US-25](./us.md) |
| Increment | R3 |
| Statut | Prete |
| ADR | 0003, 0005, 0007, 0008 |
| Architecture commune | [ARCHITECTURE-R3](../ARCHITECTURE-R3.md) |
| Slice code | `src/DataDico/Features/Mcp/ListDatasources` |

## Fichiers

- `Features/Mcp/ListDatasources/ListDatasourcesTool.cs` : `[McpServerToolType] sealed class`, methode `ListDatasources`.
- `Features/Mcp/ListDatasources/ListDatasourcesHandler.cs` : requete catalogue (lecture seule, `AsNoTracking`).
- `Features/Mcp/ListDatasources/ListDatasourcesResult.cs` : DTO de resultat (liste blanche de champs).
- `Features/Mcp/ListDatasources/README.md`.
- `Shared/Mcp/McpCursor.cs`, `Shared/Mcp/CatalogVisibility.cs` (crees ici, reutilises par US-26/US-27).
- `Shared/Catalog/CatalogTransactions.cs` (cree ici) : `BeginReadAsync(db, ct)` = transaction differee courte ; US-37 y ajoute `BeginWriteAsync`.
- `Shared/Mcp/McpServerSetup.cs` (modifie) : `.WithTools<ListDatasourcesTool>(McpJson.Options)` ; `McpToolNames.Delivered` += `list_datasources`.
- Tests : `tests/DataDico.Tests/Features/Mcp/ListDatasourcesTests.cs`, `tests/DataDico.Tests/Shared/McpCursorTests.cs`.

## Contrats

Outil `list_datasources` - titre "Lister les sources du dictionnaire". Description : "Liste les sources documentees (cle, nom, description, moteur, volumetrie). Ne renvoie ni schema detaille ni information de connexion. Utiliser la cle `datasource` dans search_tables et get_tables_context."

Entree (`inputSchema`) :

| Parametre | Type | Requis | Regle |
|---|---|---|---|
| `limit` | integer | non | 1..`DatasourcesPageSizeMax` (200), defaut 50 |
| `cursor` | string | non | `nextCursor` d'une page precedente |

Sortie (succes, `structuredContent` et texte identiques) :

```json
{
  "items": [
    {
      "datasource": "3f6c2a9e-6f1b-4a77-9b1e-0c8f0f5d1a20",
      "displayName": "CRM",
      "description": "Base commerciale : clients, commandes",
      "engine": "mysql",
      "schemaCount": 2,
      "schemas": ["dd_sales", "dd_ref"],
      "schemasTruncated": false,
      "objectCount": 42,
      "lastImportedAt": "2026-12-07T21:00:00Z",
      "connectionConfigured": true
    }
  ],
  "total": 3,
  "returned": 1,
  "limit": 1,
  "hasMore": true,
  "nextCursor": "eyJ2IjoxLCJ0IjoibGlzdF9kYXRhc291cmNlcyIs..."
}
```

- `description` : `Sources.Description` si `DescriptionStatus = documented` (R2), sinon `null`.
- `schemas` / `schemaCount` / `objectCount` : calcules sur les seuls objets visibles (`CatalogVisibility`) ; `schemas` tries ordinal, au plus `DatasourceSchemaNamesMax` (50), `schemasTruncated` sinon.
- `lastImportedAt` : `null` si la source n'a jamais ete importee (declaree seulement).
- `connectionConfigured` : `true` si la source porte des parametres de connexion (hote renseigne), `false` pour une source importee hors ligne. N'implique aucun test de connexion : l'outil n'ouvre jamais de connexion vers MySQL/SQL Server.
- Champs **jamais** presents : `id` SQLite, `host`, `port`, `database`, `username`, `secretRef`, `encrypt`, `trustServerCertificate`, alias externes, chaine de connexion.

Erreurs d'outil : `invalid-argument` (`limit` hors bornes), `invalid-cursor`, `catalog-busy`, `catalog-unavailable`, `unexpected` (format : architecture R3).

## Regles / Algorithme

1. Valider `limit` ; decoder `cursor` (`McpCursor.Decode(cursor, tool: "list_datasources", filtersHash: <empreinte vide>)`), checkpoint = `[sourceId, empreinte(displayName, key)]`. Relire la cle courante par `sourceId` et rejeter le curseur si l'empreinte differe.
2. Transaction de lecture courte (`CatalogTransactions.BeginReadAsync`).
3. Requete keyset : sources triees par `DisplayName` (ordinal) puis `Key` ; `WHERE (DisplayName, Key) > (curseur)` ; `Take(limit + 1)` pour determiner `hasMore`.
4. Pour les sources de la page seulement : agregats `COUNT` des objets visibles par source et noms de schemas distincts (une requete groupee `SourceId, Schema` limitee aux `SourceId` de la page). Les colonnes et contraintes ne sont jamais chargees.
5. `total` = nombre total de sources ; `nextCursor` = point de reprise compact de la derniere ligne si `hasMore`, sinon `null`.
6. Projection vers le DTO de liste blanche (aucune entite serialisee).

Une source sans objet visible (tous ignores/retires, ou jamais importee) reste listee avec `objectCount: 0` : elle est decouvrable.

## Limites chiffrees

| Limite | Valeur |
|---|---|
| Sources par page | defaut 50, max 200 |
| Noms de schemas par source | 50 (`schemasTruncated`) |
| Longueur de curseur | 1024 |

## Configuration client

Aucune configuration specifique : outil disponible des que le client est branche (US-03 stdio, US-28 HTTP). Exemple d'appel brut :

```json
{ "jsonrpc": "2.0", "id": 2, "method": "tools/call", "params": { "name": "list_datasources", "arguments": { "limit": 20 } } }
```

## Tests

Catalogue de test (`CatalogSeed`) : source `CRM` (mysql, connexion declaree avec hote `db.internal`, utilisateur `crm_ro`, `SecretRef` `CRM_PWD`, secret sentinelle `S3cr3t-Sentinel` dans `DATADICO_SECRET_CRM_PWD`), source `ERP` (sqlserver, importee hors ligne sans connexion), source `Vide` (declaree, jamais importee) ; objets dont un ignore et un retire.

| Critere | Test |
|---|---|
| CA1 identifiants et descriptions sans schemas detailles | `ListDatasourcesTests.Lists_keys_and_descriptions_of_imported_sources` (client MCP en memoire : 3 sources, cles et descriptions attendues). `ListDatasourcesTests.Result_contains_no_object_or_column_detail` (aucune propriete `columns`, `objects`, `foreignKeys` dans le JSON ; intercepteur de commandes EF : aucune requete sur `CatalogColumns`). `ListDatasourcesTests.Counts_exclude_ignored_and_retired_objects`. |
| CA2 sources connectee et hors ligne sans secret | `ListDatasourcesTests.Connected_and_offline_sources_are_both_listed` (`connectionConfigured` true/false). `ListDatasourcesTests.No_connection_field_or_secret_in_response` : le JSON (structure + texte) ne contient ni `db.internal`, ni `crm_ro`, ni `CRM_PWD`, ni `S3cr3t-Sentinel`, ni les noms de proprietes `host`, `port`, `database`, `username`, `secretRef`. `ListDatasourcesTests.Never_opens_source_connection` (introspecteur factice qui echoue s'il est appele). |
| Pagination et bornes | `ListDatasourcesTests.Pages_through_all_sources_without_loss` (205 sources, `limit` 100 : 3 pages, union = 205 cles distinctes, `hasMore` false a la fin). `ListDatasourcesTests.Limit_out_of_range_returns_invalid_argument` (0 et 201 -> `isError`, code `invalid-argument`, `details[0].path == "limit"`). `ListDatasourcesTests.Foreign_cursor_returns_invalid_cursor` (curseur de `search_tables`). `McpCursorTests` (aller-retour, base64 invalide, version inconnue, longueur > 1024, empreinte differente). |
| Socle | `ListDatasourcesTests.Empty_catalog_returns_empty_page` ; `ListDatasourcesTests.Tool_is_annotated_read_only`. |

## Hors perimetre

Test de connectivite depuis MCP, filtre par moteur, recherche plein texte des sources, exposition des alias de cles.
