# Architecture technique commune - R3 Contexte MCP

Statut : Prete. ADR appliques : 0002, 0003, 0004, 0005, 0007, 0009, 0013, 0015 (Acceptee), 0016 (Acceptee). Complete [ARCHITECTURE-R1](../R1/ARCHITECTURE-R1.md) et suppose livrees les annotations R2 (voir "Modele R2 suppose"). Les specs techniques des stories R3 referencent ce document au lieu de le repeter.

## Vue d'ensemble

```text
client MCP stdio (VS Code...) --stdin/stdout--> [ datadico mcp stdio --data-dir <dir> ]
                                                  Generic Host, pas de Kestrel ni de Vue, journaux sur stderr
                                                  AddDataDicoMcpServer().WithStdioServerTransport()
                                                          |
                                                          v  lecture (WAL)
                                                 <data-dir>/catalog.db   (migrations sous catalog.migrate.lock)
                                                          ^  lecture + ecriture API (WAL)
                                                          |
navigateur (Vue) --> /api/*  --+
client MCP HTTP  --> /mcp    --+--> [ datadico serve --port 5178 ]  Kestrel loopback, LocalRequestGuard
  http://127.0.0.1:5178/mcp                       AddDataDicoMcpServer().WithHttpTransport() + MapMcp("/mcp")
```

Un seul executable (ADR-0002). Les deux modes enregistrent les outils par la meme methode `AddDataDicoMcpServer()` : seule la ligne de transport differe. Plusieurs processus stdio et un service `serve` peuvent ouvrir le meme catalogue simultanement (US-37).

## Arborescence ajoutee

```text
src/DataDico/
  Shared/
    Mcp/                              code commun aux outils et aux deux hotes (>= 2 slices)
      McpServerSetup.cs               AddDataDicoMcpServer(this IServiceCollection) : IMcpServerBuilder
      McpToolNames.cs                 constantes + liste Delivered (ordre stable)
      McpToolRunner.cs                execution d'un outil : correlationId, mapping d'erreurs, serialisation
      McpToolException.cs             exception metier portant un McpErrorCode
      McpErrorCode.cs                 codes d'erreur d'outil (kebab-case)
      McpJson.cs                      JsonSerializerOptions des reponses (camelCase, nulls ecrits)
      McpLimitsOptions.cs             options DataDico:Limits:Mcp + validation au demarrage
      McpCursor.cs                    curseurs opaques (encode/decode/verification d'empreinte)
      QualifiedName.cs                analyse et formatage canonique schema.nom
      CatalogVisibility.cs            filtres IQueryable : objets/colonnes/relations exposables
    Catalog/
      CatalogMigrator.cs              (modifie US-37) verrou, re-verification, WAL
      CatalogConnectionInterceptor.cs (US-37) PRAGMA a l'ouverture de chaque connexion
      CatalogTransactions.cs          BeginReadAsync (deferred, cree par US-25) / BeginWriteAsync (immediate, US-37)
      CatalogConnectionFactory.cs     (US-37) chaine de connexion (Default Timeout=5, Foreign Keys)
      CatalogOptions.cs               (US-37) DataDico:Catalog (BusyTimeoutSeconds, MigrationLockTimeoutSeconds)
      CatalogBusy.cs                  (US-37) detection SQLITE_BUSY/LOCKED -> catalog-busy
      IncomingForeignKeys.cs          (US-27) extrait de Catalog/BrowseCatalog, partage avec GetTablesContext
    Security/
      LocalRequestGuard.cs            (modifie US-28) regle specifique /mcp (ADR-0016)
  Features/Mcp/
    StdioHost/                        US-03 : StdioHostBuilder, McpCommand, README.md
    ListDatasources/                  US-25 : ListDatasourcesTool, ListDatasourcesHandler, README.md
    SearchTables/                     US-26 : SearchTablesTool, SearchTablesHandler, README.md
    GetTablesContext/                 US-27 : GetTablesContextTool, GetTablesContextHandler, ContextSizeBudget, README.md
    HttpTransport/                    US-28 : McpHttpEndpoints (MapDataDicoMcp), README.md
tests/DataDico.Tests/
  Support/McpInMemory.cs              serveur MCP en memoire (pipes) + McpClient du SDK
  Support/CatalogSeed.cs              constructeur de catalogue de test (sources, objets, annotations R2)
  Support/DataDicoProcess.cs          lancement de `dotnet DataDico.dll ...` (stdio / serve), port libre, stderr capture
  Features/Mcp/<Slice>Tests.cs        tests unitaires + client MCP en memoire
  Process/*ProcessTests.cs            tests multi-processus reels ([Trait("Category","Process")])
docs/guides/clients-mcp.md            guide utilisateur (exemples de configuration, livre par US-03/US-28)
```

## Packages

| Package | Projet | Usage |
|---|---|---|
| `ModelContextProtocol` (2.x, 2.4.1 a la redaction) | `src/DataDico` | serveur, attributs, transport stdio |
| `ModelContextProtocol.AspNetCore` (meme version) | `src/DataDico` | `WithHttpTransport`, `MapMcp` |
| `ModelContextProtocol` (meme version) | `tests/DataDico.Tests` | `McpClient`, `StreamClientTransport`, `StdioClientTransport`, `HttpClientTransport` |

Les versions sont epinglees dans `Directory.Packages.props` si present, sinon dans les `.csproj`. Pas de Native AOT (ADR-0002).

## Enregistrement du serveur MCP

```csharp
// Shared/Mcp/McpServerSetup.cs
public static IMcpServerBuilder AddDataDicoMcpServer(this IServiceCollection services) =>
    services.AddMcpServer(o =>
        {
            o.ServerInfo = new Implementation { Name = "datadico", Version = AppVersion.Current };
            o.ServerInstructions = McpServerSetup.Instructions;
        })
        .WithTools<ListDatasourcesTool>(McpJson.Options)
        .WithTools<SearchTablesTool>(McpJson.Options)
        .WithTools<GetTablesContextTool>(McpJson.Options);
```

- Liste explicite (pas `WithToolsFromAssembly`) : un outil n'est expose que s'il est livre ; `McpToolNames.Delivered` = `["list_datasources", "search_tables", "get_tables_context"]` a la fin de R3 et sert d'oracle aux tests.
- `Instructions` (texte fixe, francais sans accents) : "Utiliser list_datasources pour choisir une source, search_tables pour trouver des objets, puis get_tables_context sur une liste courte de noms qualifies. Les objets ignores ou retires ne sont jamais exposes."
- Hote stdio : `services.AddDataDicoMcpServer().WithStdioServerTransport();`
- Hote serve : `services.AddDataDicoMcpServer().WithHttpTransport(o => { o.SessionMode = HttpServerSessionMode.Stateless; o.EnableLegacySse = false; });` puis `app.MapMcp("/mcp")`.
- Tests : `services.AddDataDicoMcpServer().WithStreamServerTransport(clientToServer.Reader.AsStream(), serverToClient.Writer.AsStream());` et cote client `new StreamClientTransport(clientToServer.Writer.AsStream(), serverToClient.Reader.AsStream())` (`System.IO.Pipelines.Pipe`).

## Conventions des outils

- Classe `sealed` `[McpServerToolType]` dans la slice, methode d'instance `[McpServerTool(Name = "...", Title = "...", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false, UseStructuredContent = true, OutputSchemaType = typeof(<Resultat>))]` avec `[Description]` (francais sans accents) sur la methode et chaque parametre. Le SDK cree une portee DI par requete : la classe recoit son handler et `McpToolRunner` par constructeur.
- Signature : parametres primitifs/tableaux (schema JSON genere par le SDK), `CancellationToken` en dernier, retour `Task<CallToolResult>`.
- `McpToolRunner.RunAsync(toolName, Func<CancellationToken, Task<object>> body, ct)` :
  1. genere `correlationId` (GUID format `N`), ouvre une portee de journal (`tool`, `correlationId`) ;
  2. execute le handler ; succes -> `CallToolResult { StructuredContent = <payload JsonElement>, Content = [TextContentBlock(<meme JSON>)], IsError = false }` ;
  3. `McpToolException` -> `IsError = true`, `StructuredContent = null` (le schema de sortie annonce ne decrit que le succes), `Content = [TextContentBlock("{ \"error\": { code, message, details, correlationId } }")]` : JSON compact, analysable par le client ;
  4. `SqliteException` BUSY/LOCKED (voir US-37) -> `catalog-busy` ; `OperationCanceledException` sur jeton annule -> relancee (le SDK repond a l'annulation) ; toute autre exception -> `unexpected` (message fixe, type d'exception journalise, jamais le message brut).
- En succes, le contenu texte est identique au contenu structure (clients sans support `structuredContent`) ; le schema de sortie est genere par le SDK depuis `OutputSchemaType` (DTO de resultat de la slice).
- `McpJson.Options` : `JsonSerializerDefaults.Web` (camelCase), nulls ecrits, enums representes par des chaines deja en kebab-case dans les DTO, `WriteIndented = false`, encodeur `JavaScriptEncoder.UnsafeRelaxedJsonEscaping` interdit (encodeur par defaut).
- Aucun etat entre deux appels : pas de cache du catalogue en memoire ; chaque appel ouvre une transaction de lecture courte (`CatalogTransactions.BeginReadAsync`) pour une vue coherente (US-37).
- Les erreurs de protocole (outil inconnu, JSON-RPC invalide, parametre de type incorrect avant liaison) restent gerees par le SDK (erreurs JSON-RPC). Les erreurs de validation metier des arguments sont des erreurs d'outil `invalid-argument` (exploitables par le modele).

## Codes d'erreur d'outil (`McpErrorCode`)

| Code | Cas | Outils |
|---|---|---|
| `invalid-argument` | valeur hors bornes, chaine trop longue, enum inconnue ; `details` = `[{ path, code, message }]` (`code` : `required`, `out-of-range`, `too-long`, `invalid-value`) | tous |
| `invalid-cursor` | curseur illisible, trop long, version inconnue ou emis pour d'autres filtres | list_datasources, search_tables |
| `datasource-not-found` | cle de source inconnue | search_tables, get_tables_context |
| `request-too-large` | plus de noms demandes que `ContextMaxObjects` ; `details[0]` = `{ path: "tables", code: "too-many", message, max }` | get_tables_context |
| `catalog-busy` | verrou SQLite non obtenu dans le delai borne (5 s) | tous |
| `catalog-unavailable` | fichier catalogue illisible/corrompu en cours d'execution | tous |
| `unexpected` | autre exception (message fixe) | tous |

Messages francais fixes par code (pas de message de pilote). Une indisponibilite d'objet dans `get_tables_context` n'est pas une erreur d'outil : elle figure dans la reponse en succes (`unavailable[]`).

## Identites et noms qualifies

- Une source est designee par `datasource` = `Sources.Key` (GUID portable, ADR-0005), jamais par l'Id SQLite ni le libelle.
- Nom qualifie canonique (`QualifiedName.Format`) : `schema.nom`. Une partie contenant `.`, `"` ou un espace en tete/fin est entouree de guillemets doubles, `"` double (`"ma.base"."t""x"`). Chaque partie fait au plus 300 caracteres. Avec l'echappement maximal des deux parties, le nom qualifie complet fait au plus `QualifiedName.MaxLength = 1205` caracteres (`2 x (2 x 300 + 2) + 1`). `QualifiedName.TryParse` accepte cette longueur complete ; pas de normalisation de casse (comparaison ordinale, ADR-0005).
- `search_tables` renvoie `qualifiedName` sous cette forme : il peut etre repasse tel quel a `get_tables_context`.

## Visibilite (`CatalogVisibility`)

| Element | Expose par MCP si |
|---|---|
| Source | toujours (catalogue decouvrable meme hors ligne) |
| Objet | `Status = active` et `IsIgnored = false` |
| Colonne | colonne `active` d'un objet visible |
| FK physique sortante | toujours listee pour un objet visible ; `relatedAvailable` indique si la cible est visible |
| FK physique entrante | seulement depuis un objet visible |
| Relation metier | `Status = valid`, les deux objets visibles, toutes les colonnes des paires actives ; sinon comptee dans `omittedRelations` |

## Modele R2 utilise

Source : [ARCHITECTURE-R2](../R2/ARCHITECTURE-R2.md) et [ADR-0015](../../adr/0015-annotations-versionnees-et-plan-import.md). R3 ne cree aucune migration de schema metier ; US-37 ne modifie que la configuration de connexion et le migrateur.

| Table | Champs lus par MCP |
|---|---|
| `Sources` | `Key`, `DisplayName`, `Engine`, `Description` + `DescriptionStatus`, `LastImportedAt`, `Host` (seulement pour calculer `connectionConfigured`) |
| `CatalogObjects` | `Schema`, `Name`, `Kind`, `Status`, `NativeComment`, `Description` + `DescriptionStatus`, `Domain`, `IsIgnored`, contraintes JSON |
| `CatalogColumns` | colonnes techniques R1, `Status`, `NativeComment`, `Description` + `DescriptionStatus`, `IsSensitive`, `EnumValuesJson` (`[{ value, label }]`, max 500 en R2) |
| `BusinessRelations` | `Key`, `SourceId`, `FromObjectId`, `ToObjectId`, `Name`, `Description`, `Status` (`valid`/`orphaned`) |
| `BusinessRelationColumns` | `RelationId`, `Ordinal`, `FromColumnId`, `ToColumnId` |

Regle d'annotation exposee : une description d'annotation n'est renvoyee que si `DescriptionStatus = documented` (sinon `null`) ; `AnnotationVersion`, `AnnotatedAt`, `OrphanReasonsJson` ne sont jamais exposes par MCP.

## Limites MCP (options `DataDico:Limits:Mcp`, validees au demarrage, testees aux bornes)

| Option | Defaut | Bornes acceptees | Usage |
|---|---|---|---|
| `DatasourcesPageSizeDefault` / `DatasourcesPageSizeMax` | 50 / 200 | 1..500 | list_datasources `limit` |
| `DatasourceSchemaNamesMax` | 50 | 1..500 | noms de schemas par source listee |
| `SearchPageSizeDefault` / `SearchPageSizeMax` | 20 / 50 | 1..200 | search_tables `limit` |
| `SearchQueryMaxLength` | 200 | 1..1000 | search_tables `query` |
| `SearchMaxTerms` | 5 | 1..20 | mots de `query` |
| `SummaryMaxChars` | 200 | 50..2000 | resume d'objet |
| `ContextMaxObjects` | 10 | 1..50 | get_tables_context `tables` |
| `ContextMaxColumnsPerObject` | 500 | 10..5000 | colonnes par objet |
| `ContextMaxEnumValuesPerColumn` | 100 | 1..1000 | valeurs documentees par colonne |
| `ContextMaxIncomingPerObject` | 50 | 0..500 | FK entrantes + relations metier entrantes par objet |
| `ContextMaxResponseBytes` | 131072 | 16384..1048576 | taille UTF-8 du JSON structure |
| `CursorMaxLength` | 1024 | fixe | curseurs |
| `NameMaxLength` | 300 | fixe | parties de nom qualifie, filtres `schema` |
| `QualifiedNameMaxLength` | 1205 | fixe (`QualifiedName.MaxLength`) | noms qualifies complets, notamment `get_tables_context.tables[]` |

Toute limite atteinte est visible dans la reponse (`hasMore`/`nextCursor`, `truncated`, `columnsTruncated`, `notReturned`, `request-too-large`) : aucun succes ne dissimule une troncature (EF-10).

## Curseurs (`McpCursor`)

- Format : base64url (sans padding) d'un JSON compact `{ "v": 1, "t": "<outil>", "f": "<empreinte>", "k": [ ...point de reprise... ] }`.
- `k` est un point de reprise compact propre a l'outil, pas une chaine a interpreter par le client. `list_datasources` utilise l'Id de source et l'empreinte de `(DisplayName, Key)` ; `search_tables` utilise `rank`, l'Id d'objet et l'empreinte de `(rank, Schema, Name, Source.Key)`. Le handler relit l'ancienne cle du checkpoint dans la transaction courante et rejette le curseur si l'empreinte ne correspond plus. Ainsi, la taille ne depend plus de la longueur ou de l'encodage JSON des noms legaux.
- `f` = 16 premiers caracteres hex du SHA-256 des filtres normalises (`query` reduit/trim, `datasource`, `schema`, `kind`), hors `limit` (changer `limit` entre deux pages est permis).
- L'encodage applique la meme limite fixe que le decodage, les options et le schema MCP (`CursorMaxLength = 1024`). Un point de reprise qui ne peut pas tenir dans cette limite est une erreur interne, jamais un `nextCursor` invalide.
- Deterministe (ni horodatage ni aleatoire) : meme catalogue + memes parametres => meme curseur, quel que soit le transport.
- Pagination par cle (keyset) : chaque element visible pendant tout le parcours est renvoye exactement une fois ; un element cree, retire ou ignore pendant le parcours peut apparaitre ou non. `total` est recalcule a chaque page.

## Securite

- Aucun champ de connexion (hote, port, base, utilisateur, `SecretRef`, options TLS) n'est present dans un DTO MCP : DTO dedies en liste blanche, jamais d'entite serialisee.
- Aucune valeur metier n'est lue (les valeurs d'enumeration sont celles saisies en R2).
- stdio : stdout reserve au protocole ; `Console.SetOut(Console.Error)` des le demarrage du mode stdio ; tous les journaux sur stderr.
- HTTP : `/mcp` derriere `LocalRequestGuard` avec la regle de l'ADR-0016 (loopback, Host, Origin etranger refuse, `X-DataDico-Request` non exige, `Content-Type: application/json` exige pour POST). Aucune politique CORS. Mode sans etat (`Stateless`).
- Journaux d'outil : nom d'outil, `correlationId`, duree, nombre d'elements, code d'erreur ; jamais les arguments (`query`, noms) au-dela du niveau `Debug`.

## Codes de sortie (precision R3)

| Code | Signification | Modes |
|---|---|---|
| 0 | arret normal (stdin ferme, SIGTERM, Ctrl+C) | serve, mcp stdio |
| 1 | erreur d'execution (port occupe, exception de demarrage) | serve, mcp stdio |
| 2 | ligne de commande invalide | tous |
| 3 | `catalog-newer-than-binary` | serve, mcp stdio |
| 4 | `catalog-locked` (verrou de migration non obtenu) | serve, mcp stdio |

## Configuration client (resume, detail dans US-03 / US-28 et `docs/guides/clients-mcp.md`)

VS Code `.vscode/mcp.json` :

```json
{
  "servers": {
    "datadico": {
      "type": "stdio",
      "command": "/opt/datadico/datadico",
      "args": ["mcp", "stdio", "--data-dir", "/Users/moi/Library/Application Support/DataDico"]
    },
    "datadico-http": {
      "type": "http",
      "url": "http://127.0.0.1:5178/mcp"
    }
  }
}
```

## Strategie de test

| Niveau | Outil | Contenu |
|---|---|---|
| Unitaire | xUnit | `QualifiedName`, `McpCursor`, `CatalogVisibility`, `ContextSizeBudget`, options, handlers sur SQLite temporaire |
| Client MCP en memoire | `McpInMemory` (pipes + `StreamClientTransport` + `McpClient` du SDK) | `tools/list`, `tools/call`, erreurs, pagination ; meme `AddDataDicoMcpServer()` que les hotes |
| HTTP en processus | `DataDicoFactory` + `HttpClientTransport(options, factory.CreateClient())` | `/mcp`, garde locale, parite |
| Processus reel | `DataDicoProcess` + `StdioClientTransport` / `HttpClientTransport` ; lancement de `dotnet <sortie>/DataDico.dll` | stdout exclusif, arret propre, parite stdio/HTTP, multi-processus (US-37) |

- Les tests de processus sont dans `tests/DataDico.Tests/Process/`, marques `[Trait("Category","Process")]`, executes par `docker compose run --rm tests` (ADR-0013) ; delai global par test 60 s.
- Comparaison de parite : JSON structure normalise (suppression de `correlationId`, tri des proprietes), egalite stricte sinon.
