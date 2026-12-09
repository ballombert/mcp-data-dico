# Spec technique - US-26 - Rechercher des objets sans saturer le contexte

| Champ | Valeur |
|---|---|
| Story | [US-26](./us.md) |
| Increment | R3 |
| Statut | Prete |
| ADR | 0003, 0004, 0005, 0007 |
| Architecture commune | [ARCHITECTURE-R3](../ARCHITECTURE-R3.md) |
| Slice code | `src/DataDico/Features/Mcp/SearchTables` |

## Fichiers

- `Features/Mcp/SearchTables/SearchTablesTool.cs` : `[McpServerToolType] sealed class`, methode `SearchTables`.
- `Features/Mcp/SearchTables/SearchTablesHandler.cs` : validation, construction de la requete, keyset, projection.
- `Features/Mcp/SearchTables/SearchTablesResult.cs` : DTO.
- `Features/Mcp/SearchTables/README.md`.
- `Shared/Mcp/QualifiedName.cs` (cree ici, reutilise par US-27).
- `Shared/Mcp/McpServerSetup.cs` (modifie) : `.WithTools<SearchTablesTool>(McpJson.Options)` ; `McpToolNames.Delivered` += `search_tables`.
- Tests : `tests/DataDico.Tests/Features/Mcp/SearchTablesTests.cs`, `tests/DataDico.Tests/Shared/QualifiedNameTests.cs`.

## Contrats

Outil `search_tables` - titre "Rechercher tables et vues". Description : "Recherche des tables et vues par mot dans le schema, le nom, la description, le domaine ou le commentaire natif. Renvoie des resumes sans colonnes, pagines. Passer les qualifiedName retenus a get_tables_context. Les objets ignores ou retires ne sont jamais renvoyes."

Entree :

| Parametre | Type | Requis | Regle |
|---|---|---|---|
| `query` | string | non | trim ; 0..200 caracteres ; au plus 5 mots (separes par espaces) ; absent ou vide = tous les objets visibles (filtres appliques) |
| `datasource` | string | non | cle de source (`list_datasources`) ; inconnue -> `datasource-not-found` |
| `schema` | string | non | egalite ordinale exacte, 1..300 caracteres |
| `kind` | string | non | `table` ou `view` |
| `limit` | integer | non | 1..`SearchPageSizeMax` (50), defaut 20 |
| `cursor` | string | non | `nextCursor` precedent ; doit avoir ete emis pour les memes `query`/`datasource`/`schema`/`kind` |

Sortie :

```json
{
  "items": [
    {
      "datasource": "3f6c2a9e-6f1b-4a77-9b1e-0c8f0f5d1a20",
      "datasourceName": "CRM",
      "schema": "dd_sales",
      "name": "orders",
      "qualifiedName": "dd_sales.orders",
      "kind": "table",
      "domain": "Ventes",
      "summary": "Commandes clients validees",
      "summarySource": "annotation",
      "summaryTruncated": false,
      "columnCount": 12,
      "matchedIn": ["name", "description"]
    }
  ],
  "total": 57,
  "returned": 20,
  "limit": 20,
  "hasMore": true,
  "nextCursor": "eyJ2IjoxLCJ0Ijoic2VhcmNoX3RhYmxlcyIs..."
}
```

- `summary` : annotation `Description` si `DescriptionStatus = documented` (`summarySource: "annotation"`, meme regle que la recherche R2 US-16), sinon `NativeComment` (`"native"`), sinon `null` (`summarySource: null`) ; coupe a 200 caracteres (sans couper une paire de substitution UTF-16) avec `summaryTruncated: true`.
- `qualifiedName` : format canonique de `QualifiedName`, chaque partie au plus 300 caracteres et resultat complet au plus `QualifiedName.MaxLength = 1205` caracteres, repassable a `get_tables_context`.
- `columnCount` : colonnes actives. Aucune colonne, contrainte ni relation n'est renvoyee.
- `matchedIn` : champs ayant correspondu a au moins un mot, parmi `schema`, `name`, `description`, `domain`, `nativeComment` (aide a la selection ; vide si `query` absente).

Erreurs d'outil : `invalid-argument` (`query` trop longue ou > 5 mots, `kind` inconnu, `limit` hors bornes, `schema` trop long), `datasource-not-found`, `invalid-cursor`, `catalog-busy`, `catalog-unavailable`, `unexpected`.

## Regles / Algorithme

1. Validation des parametres (toutes les erreurs collectees dans `details`).
2. Normalisation : `query` trim, espaces multiples reduits ; mots = decoupe sur espaces. Empreinte des filtres = 128 bits du SHA-256 du tableau JSON canonique `[query, datasource, schema, kind]` -> `McpCursor`. Le cadrage JSON empeche toute collision de concatenation, y compris avec des retours a la ligne. Un curseur de recherche contient un checkpoint compact `[rank, objectId, empreinte(rank, schema, name, sourceKey)]`, pas les identifiants bruts.
3. Transaction de lecture courte. `datasource` fourni et inconnu -> `datasource-not-found`.
4. Base : `CatalogVisibility.VisibleObjects(db)` (`Status = active`, `IsIgnored = false`) jointe a `Sources`, filtres `datasource`, `schema` (egalite), `kind`.
5. Correspondance : pour chaque mot `m`, motif `%m%` avec `%`, `_`, `\` echappes (`EF.Functions.Like(x, pattern, "\\")`, insensible a la casse ASCII comme US-15). Un objet correspond si **chaque** mot apparait dans au moins un des champs `Schema`, `Name`, `Description`, `Domain`, `NativeComment` (ET entre mots, OU entre champs).
6. Rang : `0` si tous les mots apparaissent dans `Name`, sinon `1` (expression `CASE` traduite en SQL).
7. Tri stable : `rank`, `Schema`, `Name`, `Source.Key` (comparaison ordinale BINARY). Au debut de la page, le handler relit par `objectId` la cle `(Schema, Name, Source.Key)` du checkpoint et verifie son empreinte. Keyset : `WHERE (rank, Schema, Name, Key) > checkpoint` exprime en predicats `OR`/`AND` ; `Take(limit + 1)`.
8. `total` = `COUNT` de la meme requete sans keyset (recalcule a chaque page). `returned` = taille de la page. `hasMore` = ligne `limit + 1` presente ; `nextCursor` construit sur le checkpoint de la derniere ligne renvoyee. Son encodage applique `CursorMaxLength` (1024), identique au decodage, aux options et au schema MCP.
9. `columnCount` par sous-requete `COUNT` sur les colonnes actives des objets de la page uniquement ; `matchedIn` calcule en memoire sur les champs deja charges (memes regles d'echappement/casse, `OrdinalIgnoreCase` limite a l'ASCII).

Garantie de non-perte : la pagination par cle renvoie chaque objet visible et correspondant pendant tout le parcours exactement une fois, quel que soit `limit` page a page ; la fin est signalee uniquement par `hasMore: false` et `nextCursor: null`. Un objet ajoute, retire ou ignore pendant le parcours peut apparaitre ou non (comportement documente dans `docs/guides/clients-mcp.md`).

## Limites chiffrees

| Limite | Valeur |
|---|---|
| Resultats par page | defaut 20, max 50 |
| `query` | 200 caracteres, 5 mots |
| Resume | 200 caracteres |
| `schema` | 300 caracteres |
| Nom qualifie complet | 1205 caracteres (`QualifiedName.MaxLength`) |
| Curseur | 1024 caracteres |
| Delai catalogue occupe | 5 s puis `catalog-busy` |

## Configuration client

Aucune. Exemple de parcours :

```json
{ "name": "search_tables", "arguments": { "query": "commande", "datasource": "3f6c2a9e-6f1b-4a77-9b1e-0c8f0f5d1a20", "limit": 20 } }
{ "name": "search_tables", "arguments": { "query": "commande", "datasource": "3f6c2a9e-6f1b-4a77-9b1e-0c8f0f5d1a20", "limit": 20, "cursor": "<nextCursor>" } }
```

## Tests

Catalogue de test : source `CRM` avec `dd_sales.orders` (description annotee "Commandes clients"), `dd_sales.order_line` (commentaire natif "Lignes de commande"), `dd_sales.customer` (nom sans le mot, domaine "Ventes"), `dd_sales.old_orders` (retire), `dd_sales.orders_tmp` (ignore), `dd_ref.orders` (homonyme dans un autre schema), source `ERP` avec `dbo.Orders` ; 120 objets `dd_bulk.t_000..t_119` de description "lot".

| Critere | Test |
|---|---|
| CA1 mot dans nom ou description, sans colonnes, exclusion ignores/retires | `SearchTablesTests.Finds_word_in_name_description_and_native_comment` (`commande` -> `orders`, `order_line`, `dd_ref.orders` si annote, ordre rang/schema/nom). `SearchTablesTests.Returns_qualified_names_and_summaries_without_columns` (aucune propriete `columns`/`foreignKeys`/`primaryKey` ; `qualifiedName` repassable a `QualifiedName.TryParse`). `SearchTablesTests.Excludes_ignored_and_retired_objects` (`old_orders`, `orders_tmp` absents meme si le mot correspond ; `total` les exclut). `SearchTablesTests.Summary_prefers_annotation_then_native_and_is_truncated_explicitly` (description de 500 car. -> 200, `summaryTruncated: true`). `SearchTablesTests.Like_wildcards_in_query_are_escaped` (`%`, `_`). `SearchTablesTests.Multiple_words_must_all_match`. |
| CA2 continuation explicite, aucun resultat perdu | `SearchTablesTests.Paging_returns_every_match_exactly_once` (`query` "lot", 120 resultats, `limit` 50 : pages 50/50/20, union = 120 noms distincts, `total` = 120 sur chaque page, derniere page `hasMore: false`, `nextCursor: null`). `SearchTablesTests.Changing_limit_between_pages_keeps_continuity` (50 puis 7 puis 50). `SearchTablesTests.Cursor_at_maximum_catalog_lengths_is_reused_on_the_next_page` (schema/nom/source a leur maxima, guillemets et non-ASCII ; appel reel page suivante avec le `nextCursor` emis). `SearchTablesTests.Cursor_from_other_filters_returns_invalid_cursor`. `SearchTablesTests.Tampered_cursor_returns_invalid_cursor`. `SearchTablesTests.Object_added_during_paging_does_not_duplicate_or_skip_existing` (insertion entre deux pages : aucun objet initial manquant ni double). `SearchTablesTests.Same_parameters_yield_same_cursor` (determinisme, prerequis de parite US-28). |
| Validation et bornes | `SearchTablesTests.Limit_bounds` (1 et 50 acceptes ; 0 et 51 -> `invalid-argument`). `SearchTablesTests.Query_of_201_chars_or_6_words_is_rejected`. `SearchTablesTests.Unknown_kind_is_rejected`. `SearchTablesTests.Unknown_datasource_returns_datasource_not_found`. `SearchTablesTests.Empty_query_lists_visible_objects_with_filters` (`kind=view`, `schema`). |
| Noms qualifies | `QualifiedNameTests` : `a.b` ; partie avec `.` ou `"` mise entre guillemets ; aller-retour `Format`/`TryParse` ; maximum complet exact 1205 ; casse preservee ; refus de `a`, `a.b.c` non cite, guillemet non ferme, partie > 300 ou resultat > 1205. `SearchTablesTests.Maximum_qualified_names_from_search_are_accepted_by_get_context_contract` : sortie US-26 reanalyseable par le contrat du futur `get_tables_context`. |

## Hors perimetre

Recherche dans les noms ou descriptions de colonnes, recherche floue/ponderee avancee, tri choisi par le client, recherche multi-catalogue.

## Questions ouvertes

- Faut-il etendre la correspondance aux descriptions de colonnes ? Non demande par la story ; possible extension ulterieure via un parametre `matchColumns`.
