# Spec technique - US-27 - Obtenir un contexte cible

| Champ | Valeur |
|---|---|
| Story | [US-27](./us.md) |
| Increment | R3 |
| Statut | Prete |
| ADR | 0003, 0004, 0005, 0007 |
| Architecture commune | [ARCHITECTURE-R3](../ARCHITECTURE-R3.md) |
| Slice code | `src/DataDico/Features/Mcp/GetTablesContext` |

## Fichiers

- `Features/Mcp/GetTablesContext/GetTablesContextTool.cs` : `[McpServerToolType] sealed class`, methode `GetTablesContext`.
- `Features/Mcp/GetTablesContext/GetTablesContextHandler.cs` : resolution des noms, chargement, relations, assemblage.
- `Features/Mcp/GetTablesContext/ContextSizeBudget.cs` : mesure de taille et repartition `objects` / `notReturned`.
- `Features/Mcp/GetTablesContext/GetTablesContextResult.cs` : DTO.
- `Features/Mcp/GetTablesContext/README.md`.
- `Shared/Catalog/IncomingForeignKeys.cs` : calcul des FK entrantes, **extrait** de `Features/Catalog/BrowseCatalog/GetObjectHandler.cs` (R1, `referencedBy`) pour etre utilise par les deux slices (ADR-0003 : pas d'appel de handler a handler). `GetObjectHandler` est modifie pour l'appeler ; son contrat HTTP est inchange.
- `Shared/Mcp/CatalogVisibility.cs` (complete) : `ValidBusinessRelations`.
- `Shared/Mcp/McpServerSetup.cs` (modifie) : `.WithTools<GetTablesContextTool>(McpJson.Options)` ; `McpToolNames.Delivered` += `get_tables_context`.
- Tests : `tests/DataDico.Tests/Features/Mcp/GetTablesContextTests.cs`, `tests/DataDico.Tests/Features/Mcp/ContextSizeBudgetTests.cs`.

## Contrats

Outil `get_tables_context` - titre "Contexte detaille d'objets choisis". Description : "Renvoie colonnes, types, descriptions, valeurs documentees, sensibilite, cles (y compris composites), FK physiques et relations metier valides pour une liste courte d'objets d'une source (noms qualifies issus de search_tables, 10 au plus). Les objets inconnus, ignores ou retires sont signales dans unavailable ; les limites atteintes sont signalees, jamais masquees."

Entree :

| Parametre | Type | Requis | Regle |
|---|---|---|---|
| `datasource` | string | oui | cle de source ; inconnue -> `datasource-not-found` |
| `tables` | string[] | oui | 1..`ContextMaxObjects` (10) noms qualifies (`schema.nom`, grammaire de l'architecture, 1205 caracteres au plus par element) ; > 10 -> `request-too-large` ; doublons (egalite ordinale) ignores en conservant le premier |
| `includeIndexes` | boolean | non | defaut `false` |

Sortie :

```json
{
  "datasource": "3f6c2a9e-6f1b-4a77-9b1e-0c8f0f5d1a20",
  "datasourceName": "CRM",
  "requested": 4,
  "objects": [
    {
      "qualifiedName": "dd_sales.order_line",
      "schema": "dd_sales",
      "name": "order_line",
      "kind": "table",
      "description": "Lignes de commande",
      "nativeComment": "Lignes",
      "domain": "Ventes",
      "columnCount": 3,
      "columnsTruncated": false,
      "columns": [
        {
          "name": "order_id", "ordinal": 1, "dataType": "int", "nativeType": "int",
          "maxLength": null, "precision": null, "scale": null, "isNullable": false,
          "defaultValue": null, "isIdentity": false, "isComputed": false,
          "description": "Commande parente", "nativeComment": null,
          "isSensitive": false, "enumValues": [], "enumValuesTruncated": false
        },
        {
          "name": "status", "ordinal": 3, "dataType": "char", "nativeType": "char(1)",
          "maxLength": 1, "precision": null, "scale": null, "isNullable": false,
          "defaultValue": "'N'", "isIdentity": false, "isComputed": false,
          "description": "Etat de la ligne", "nativeComment": null,
          "isSensitive": false,
          "enumValues": [{ "value": "N", "label": "Nouvelle" }, { "value": "X", "label": "Annulee" }],
          "enumValuesTruncated": false
        }
      ],
      "primaryKey": { "name": "PRIMARY", "columns": ["order_id", "line_no"] },
      "uniqueConstraints": [],
      "foreignKeys": [
        {
          "name": "fk_line_order", "columns": ["order_id"],
          "relatedObject": "dd_sales.orders", "relatedColumns": ["id"],
          "relatedAvailable": true, "relatedUnavailableReason": null,
          "onDelete": "CASCADE", "onUpdate": "NO ACTION"
        }
      ],
      "referencedBy": [],
      "referencedByTruncated": false,
      "businessRelations": [
        {
          "key": "9a1e4c...", "name": null, "direction": "outgoing", "relatedObject": "dd_ref.product",
          "columnPairs": [{ "column": "sku", "relatedColumn": "code" }],
          "description": "Le SKU de ligne reference le code produit"
        }
      ],
      "businessRelationsTruncated": false,
      "omittedRelations": { "orphaned": 1, "relatedObjectUnavailable": 0 },
      "indexes": null
    }
  ],
  "unavailable": [
    { "requested": "dd_sales.old_orders", "reason": "retired", "message": "Objet retire du catalogue : aucun contexte fourni.", "suggestion": null },
    { "requested": "dd_sales.Orders", "reason": "not-found", "message": "Objet inconnu dans cette source.", "suggestion": "dd_sales.orders" },
    { "requested": "orders", "reason": "invalid-name", "message": "Nom qualifie attendu : schema.nom.", "suggestion": null }
  ],
  "notReturned": [],
  "truncated": false,
  "limits": { "maxObjects": 10, "maxColumnsPerObject": 500, "maxEnumValuesPerColumn": 100, "maxIncomingPerObject": 50, "maxResponseBytes": 131072 }
}
```

Champs :

- `objects` dans l'ordre de `tables` (apres dedoublonnage), uniquement pour des objets visibles.
- Colonnes actives triees par `ordinal` ; `description` (seulement si `DescriptionStatus = documented`, sinon `null`), `isSensitive`, `enumValues` (ordre R2 conserve) = annotations R2 ; `nativeComment` = commentaire natif, separe. Meme regle pour `description` de l'objet.
- `primaryKey`, `uniqueConstraints` : colonnes dans l'ordre de la contrainte (cles composites conservees). `foreignKeys` : paires ordonnees `columns[i]` -> `relatedColumns[i]`.
- `foreignKeys[].relatedAvailable` : `false` si la cible est absente du catalogue, retiree ou ignoree ; `relatedUnavailableReason` = `not-in-catalog` | `retired` | `ignored`. La FK reste listee car elle fait partie de la definition de l'objet demande, mais elle est marquee non exploitable.
- `referencedBy` : FK physiques d'autres objets **visibles** de la source vers cet objet : `{ fromObject, name, columns, relatedColumns }`.
- `businessRelations` : relations metier valides uniquement (voir regles), identifiees par leur `key` portable (jamais l'`Id` SQLite) ; paires depuis `BusinessRelationColumns` triees par `Ordinal` ; `direction` = `outgoing` (objet = origine), `incoming` (objet = cible, paires inversees du point de vue de l'objet) ou `self`.
- `omittedRelations` : nombre de relations metier touchant l'objet et **non** exposees : `orphaned` (statut `orphaned`) et `relatedObjectUnavailable` (autre objet ignore/retire ou colonne retiree). Aucune de ces relations n'est decrite.
- `indexes` : `null` si `includeIndexes=false`, sinon liste au format du contrat JSON 1.0.
- `unavailable[].reason` : `not-found`, `ignored`, `retired`, `invalid-name`. `suggestion` : nom qualifie d'un objet **visible** egal a la casse pres (ASCII), sinon `null`. Aucun contexte n'est fourni pour ces entrees.
- `notReturned[]` : `{ qualifiedName, reason: "response-size-limit" | "object-too-large", estimatedBytes }` pour des objets visibles non inclus faute de place.
- En cas de compaction de l'enveloppe, `unavailable[].requested` ou `notReturned[].qualifiedName` peut contenir une reference `@<index>`. Elle est alors accompagnee de `identifierEncoding: "request-index"` et `requestIndex: <index>` ; cet index designe exactement la valeur de `tables` apres dedoublonnage. Ce mode ne tronque aucun identifiant et permet de le recuperer integralement depuis la demande. Sans ce mode, le nom qualifie reste present integralement.
- `truncated` : `true` si `notReturned` non vide ou si un indicateur `*Truncated` vaut `true` dans un objet.
- `truncated` vaut aussi `true` si des details facultatifs sont compactes ou si un identifiant utilise `identifierEncoding: "request-index"`.

Erreurs d'outil (aucun contexte partiel) : `invalid-argument` (`datasource` ou `tables` absent, `tables` vide, element vide), `request-too-large` (`tables.length` > 10 apres dedoublonnage ; `details[0].max = 10`), `datasource-not-found`, `catalog-busy`, `catalog-unavailable`, `unexpected`.

## Regles / Algorithme

1. Validation ; dedoublonnage ordinal ; au-dela de `ContextMaxObjects` -> `request-too-large` (refus global, pas de troncature silencieuse de la demande).
2. `QualifiedName.TryParse` de chaque entree ; il accepte au plus 300 caracteres par partie et `QualifiedNameMaxLength = QualifiedName.MaxLength = 1205` caracteres pour le nom complet ; echec -> `unavailable` `invalid-name`.
3. Transaction de lecture **unique** (`CatalogTransactions.BeginReadAsync`, deferred) pour toutes les lectures suivantes : instantane coherent (US-37).
4. Resoudre la source par `Key`. Charger en une requete les objets `(SourceId, Schema, Name)` demandes **sans** filtre de visibilite pour diagnostiquer : absent -> `not-found` (puis recherche `suggestion` parmi les visibles, `lower(Schema)=lower(@s) AND lower(Name)=lower(@n)`, au plus 1, tri ordinal) ; `Status = retired` -> `retired` ; `IsIgnored` -> `ignored` (retire prioritaire sur ignore).
5. Pour les objets visibles : colonnes actives (`Take(ContextMaxColumnsPerObject)` par ordinal, `columnCount` = total actif) ; contraintes depuis les colonnes JSON de l'objet ; valeurs d'enumeration coupees a 100 par colonne.
6. FK sortantes : pour chaque cible `(referencedSchema, referencedObject)`, une requete groupee de statut dans la meme source -> `relatedAvailable` / `relatedUnavailableReason`.
7. `referencedBy` : `IncomingForeignKeys.ForObjectsAsync(sourceId, objectIds)` filtre sur objets visibles, tri `(fromSchema, fromName, name)`, coupe a `ContextMaxIncomingPerObject`.
8. Relations metier : `BusinessRelations` (+ `BusinessRelationColumns`) dont `FromObjectId` ou `ToObjectId` est un objet demande visible. Exposee si `Status = valid` (calcule par `RelationStatusService` R2) ET les deux objets visibles (un objet ignore n'orpheline pas une relation en R2, d'ou ce filtre) ET toutes les colonnes des paires actives (verification defensive). Sinon comptee dans `omittedRelations` (`orphaned` si statut `orphaned`, sinon `relatedObjectUnavailable`). Relations entrantes coupees a `ContextMaxIncomingPerObject` (`businessRelationsTruncated`).
9. `ContextSizeBudget` : serialiser chaque objet assemble (`McpJson.Options`, UTF-8) ; enveloppe (sans objets) mesuree d'abord. Parcourir les objets dans l'ordre demande : ajouter tant que `enveloppe + somme <= ContextMaxResponseBytes` ; un objet qui ne tient pas -> `notReturned` `response-size-limit` et on continue avec les suivants (un plus petit peut tenir) ; un objet dont la taille seule depasse le budget disponible avec une enveloppe vide -> `object-too-large`. L'enveloppe finale (avec `notReturned`) est re-mesuree ; si elle depasse, le dernier objet ajoute est deplace vers `notReturned` (boucle bornee par 10). Si les diagnostics excedent encore le budget, leurs suggestions puis messages sont omis ; en dernier recours, chaque identifiant est remplace par sa reference ordinale explicite `request-index`. Aucun identifiant n'est coupe par prefixe.
10. Assembler le DTO ; aucune information n'est deduite ou completee (pas de description generee, pas de relation inferee des noms de colonnes).

## Limites chiffrees

| Limite | Valeur |
|---|---|
| Objets par appel | 10 (`request-too-large` au-dela) |
| Colonnes par objet | 500 (`columnsTruncated`, `columnCount` reel) |
| Valeurs d'enumeration par colonne | 100 (`enumValuesTruncated`) |
| FK entrantes / relations metier par objet | 50 chacune (`referencedByTruncated`, `businessRelationsTruncated`) |
| Taille du JSON structure | 131072 octets UTF-8 (`notReturned`) |
| Partie de nom qualifie | 300 caracteres |
| Nom qualifie complet | 1205 caracteres (`QualifiedName.MaxLength`) |

## Configuration client

Aucune. Exemple :

```json
{ "name": "get_tables_context", "arguments": { "datasource": "3f6c2a9e-6f1b-4a77-9b1e-0c8f0f5d1a20", "tables": ["dd_sales.orders", "dd_sales.order_line"] } }
```

## Tests

Catalogue de test : source `CRM` : `dd_sales.orders` (PK `id`), `dd_sales.order_line` (PK composite `order_id, line_no`, FK `fk_line_order` vers `orders`, colonne `status` avec 2 valeurs documentees, colonne `customer_email` sensible, une colonne retiree), `dd_ref.product`, `dd_sales.old_orders` (retire), `dd_sales.orders_tmp` (ignore), `dd_sales.audit` avec FK vers `orders_tmp` ; relations metier : `order_line.sku -> product.code` (valide), `order_line.x -> old_orders.id` (orpheline), `orders.y -> orders_tmp.z` (valide en base mais cible ignoree) ; objet `dd_bulk.wide` de 600 colonnes ; 10 objets `dd_bulk.big_00..09` d'environ 30 Ko de JSON chacun.

| Critere | Test |
|---|---|
| CA1 types, descriptions, valeurs, sensibilite, cles composites, relations valides pour ces seuls objets | `GetTablesContextTests.Returns_columns_types_descriptions_enum_values_and_sensitivity` (client MCP en memoire). `GetTablesContextTests.Composite_primary_key_and_fk_pairs_keep_order`. `GetTablesContextTests.Returns_only_requested_objects` (2 demandes -> 2 objets, aucun autre nom d'objet hors `relatedObject`/`referencedBy`). `GetTablesContextTests.Valid_business_relation_is_exposed_separately_from_fk` (`businessRelations` vs `foreignKeys`, direction `outgoing`/`incoming` selon l'objet demande). `GetTablesContextTests.Native_comment_and_annotation_are_separate`. `GetTablesContextTests.Retired_columns_are_not_exposed`. |
| CA2 indisponibilites explicites | `GetTablesContextTests.Unknown_ignored_retired_objects_are_reported_unavailable_without_context` (3 entrees `unavailable` avec raison ; aucun objet correspondant dans `objects`). `GetTablesContextTests.Case_mismatch_gives_suggestion_never_ignored_object`. `GetTablesContextTests.Unqualified_name_is_invalid_name`. |
| Chaine search -> get | `SearchTablesTests.Maximum_qualified_names_from_search_are_accepted_by_get_context_contract` : un nom qualifie de 1205 caracteres emis par US-26 est accepte par le parseur utilise par US-27, sans changer `ContextMaxObjects = 10` ni `ContextMaxResponseBytes = 131072`. |
| CA2 relation orpheline jamais presentee valide | `GetTablesContextTests.Orphaned_relation_is_omitted_and_counted` (`omittedRelations.orphaned == 1`, absente de `businessRelations`). `GetTablesContextTests.Relation_to_ignored_object_is_omitted_and_counted` (`relatedObjectUnavailable == 1`). `GetTablesContextTests.Fk_to_ignored_target_is_marked_unavailable` (`audit` : `relatedAvailable: false`, `relatedUnavailableReason: "ignored"`). `GetTablesContextTests.Incoming_fk_from_ignored_object_is_hidden`. |
| CA2 demande trop grande / limites explicites | `GetTablesContextTests.Eleven_tables_return_request_too_large` (et 10 acceptes ; 11 dont un doublon -> 10, accepte). `GetTablesContextTests.Response_size_limit_moves_objects_to_not_returned` (10 objets `big_*` en un appel : JSON <= 131072 octets, 4 dans `objects` dans l'ordre demande, 6 dans `notReturned` `response-size-limit`, `truncated: true` ; chaque nom demande figure exactement une fois dans `objects`, `notReturned` ou `unavailable`). `GetTablesContextTests.Wide_object_columns_are_truncated_explicitly` (600 -> 500, `columnCount: 600`, `columnsTruncated: true`). `GetTablesContextTests.Enum_values_over_100_are_truncated_explicitly`. `ContextSizeBudgetTests` (objet seul trop grand -> `object-too-large` ; objet suivant plus petit inclus ; re-mesure de l'enveloppe). |
| Erreurs et coherence | `GetTablesContextTests.Unknown_datasource_returns_datasource_not_found`. `GetTablesContextTests.Empty_tables_returns_invalid_argument`. `GetTablesContextTests.No_connection_field_or_secret_in_response` (sentinelle comme US-25). `GetTablesContextTests.Reads_use_a_single_read_transaction` (intercepteur de transactions : une seule transaction). `IncomingForeignKeysTests` + test R1 `BrowseCatalogTests.Search_then_get_object_returns_structure` toujours vert apres extraction. |

## Hors perimetre

Inference de relations a partir des noms, lecture de valeurs metier ou d'echantillons, contexte multi-sources dans un meme appel, selection de colonnes par l'appelant, generation SQL.

## Questions ouvertes

- Une FK physique vers un objet **ignore** revele le nom de cet objet (`relatedObject`). Retenu car il fait partie de la definition technique de l'objet demande ; a confirmer par le produit (alternative : masquer le nom et ne garder que `relatedAvailable: false`).
- Les limites (10 objets, 128 Kio) sont des valeurs initiales a confirmer en recette avec des clients reels (EF section 8).
