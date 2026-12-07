# Spec technique - US-18 - Ajouter une relation metier

| Champ | Valeur |
|---|---|
| Story | [US-18](./us.md) |
| Increment | R2 |
| Statut | Prete |
| ADR | 0003, 0004, 0005, 0009, 0015 (Proposee) |
| Architecture commune | [ARCHITECTURE-R2](../ARCHITECTURE-R2.md) |
| Slice code | `src/DataDico/Features/Relations/BusinessRelations` |

## Fichiers

- `Features/Relations/BusinessRelations/BusinessRelationsEndpoints.cs`, `BusinessRelationsHandler.cs`, `RelationRequest.cs`, `RelationResponse.cs`, `RelationValidator.cs`, `README.md`.
- `Shared/Catalog/BusinessRelationEntity.cs`, `BusinessRelationColumnEntity.cs`, configuration dans `CatalogDbContext` (migration `R2Annotations`).
- `Shared/Catalog/RelationStatusService.cs` : recalcul `valid`/`orphaned` (utilise aussi par ApplyImport et le renommage).
- `Shared/Http/ETags.cs` (US-16).
- Modifie : `Features/Catalog/BrowseCatalog/GetObjectHandler.cs` : champ `businessRelations` (sortantes et entrantes) distinct de `foreignKeys` / `referencedBy`.

## Contrats

`RelationRequest` :

```json
{ "fromObjectId": 42, "toObjectId": 57, "name": "commande-client",
  "description": "orders.customer_ref correspond a customer.code (pas de FK physique)",
  "columnPairs": [ { "fromColumnId": 410, "toColumnId": 571 } ] }
```

`RelationResponse` :

```json
{ "id": "…", "key": "9a1e…", "type": "business", "status": "valid", "orphanReasons": [],
  "name": "commande-client", "description": "…",
  "from": { "objectId": 42, "qualifiedName": "dd_sales.orders" },
  "to": { "objectId": 57, "qualifiedName": "dd_crm.customer" },
  "columnPairs": [ { "ordinal": 1, "from": { "columnId": 410, "name": "customer_ref" }, "to": { "columnId": 571, "name": "code" } } ],
  "version": 1, "createdAt": "…", "updatedAt": "…" }
```

| Route | Succes | Erreurs |
|---|---|---|
| `GET /api/relations?sourceId=&objectId=&status=valid,orphaned,all&page=&pageSize=` | 200 page (`items`, `total`) | 400 pagination |
| `GET /api/relations/{id}` | 200 + `ETag` | 404 `relation-not-found` |
| `POST /api/relations` | 201 + `Location` + `ETag` | 400 `validation-failed`, 409 `relation-duplicate` |
| `PUT /api/relations/{id}` (If-Match) | 200 + `ETag` | 400, 404, 428 `if-match-required`, 409 `annotation-conflict`, 409 `relation-duplicate` |
| `DELETE /api/relations/{id}` (If-Match) | 204 | 404, 428, 409 `annotation-conflict` |

Codes `errors[]` (chemin exact du champ incoherent) :

| Chemin | Code |
|---|---|
| `fromObjectId`, `toObjectId` | `required`, `object-not-found`, `object-retired`, `cross-source-relation` (sur `toObjectId`) |
| `columnPairs` | `required` (liste vide), `too-many-pairs` (> 32), `duplicate-pair` |
| `columnPairs[i].fromColumnId` / `toColumnId` | `pair-incomplete` (valeur absente), `column-not-found`, `column-not-in-object` (colonne d'un autre objet), `column-retired` |
| `description` | `required`, `too-long` (> 2000) |
| `name` | `too-long` (> 100) |

## Donnees

Tables `BusinessRelations` et `BusinessRelationColumns` (architecture). `Key` genere a la creation (GUID `N`), jamais modifie : identite portable pour l'export (US-19). `SourceId` = source des deux objets.

## Regles

1. Valider la structure (champs requis, bornes), puis charger objets et colonnes en une requete ; collecter toutes les erreurs (pas d'arret a la premiere).
2. Creation/modification refusee sur objet ou colonne retires ; une relation orpheline existante peut etre corrigee par `PUT` (ses paires deviennent alors valides).
3. Doublon : meme `(FromObjectId, ToObjectId, paires ordonnees)` qu'une autre relation de la source -> 409 `relation-duplicate` avec `existingId`. Une relation identique a une FK physique est acceptee (les deux types restent distincts).
4. Ecriture : `PUT` remplace description, nom et paires (suppression/reinsertion des `BusinessRelationColumns`), `Version++` via jeton de concurrence ; `RelationStatusService.Recompute` avant `SaveChanges`.
5. Aucune lecture des sources ; aucune verification de compatibilite de types (information affichee seulement).

## Frontend

- `features/relations/RelationsPanel.vue` (dans `ObjectView.vue`) : section *Relations metier* separee de *Cles etrangeres*, badge *Orpheline* et raisons.
- `features/relations/RelationForm.vue` : choix de l'objet cible (recherche catalogue de la meme source), lignes de paires ordonnees (selecteurs de colonnes actives de chaque objet, ajout/suppression/ordre), description obligatoire ; erreurs `errors[].path` affichees sur le champ correspondant.
- `features/relations/relationsApi.ts` (ETag / If-Match, dialogue 409 comme US-16).

## Tests

| Critere | Test |
|---|---|
| CA1 relation avec paires ordonnees et explication, distincte des FK | `BusinessRelationsTests.Create_composite_relation_keeps_pair_order` (2 paires, ordre restitue) ; `BusinessRelationsTests.Object_detail_lists_business_relations_apart_from_foreign_keys` (objet avec FK physique + relation metier) ; `BusinessRelationsTests.Relation_survives_restart`. |
| CA2 paire incomplete ou colonne d'un autre objet refusee avec champ indique | `BusinessRelationsTests.Incomplete_pair_is_rejected_with_path` (`columnPairs[1].toColumnId`, `pair-incomplete`) ; `BusinessRelationsTests.Column_of_other_object_is_rejected_with_path` (`column-not-in-object`) ; `BusinessRelationsTests.Rejected_relation_writes_nothing`. |
| Bornes et concurrence | `RelationValidatorTests` (theorie : 0/32/33 paires, paire dupliquee, objets de sources differentes, objet retire, description 2000/2001) ; `BusinessRelationsTests.Duplicate_relation_returns_409` ; `BusinessRelationsTests.Stale_version_returns_409` ; `RelationStatusServiceTests` (objet retire, colonne retiree -> `orphaned` avec raisons). |

## Hors perimetre

Relations entre sources differentes ; cardinalite et type de jointure ; suggestion automatique de relations ; exposition MCP (R3).

## Questions ouvertes

- Relations inter-sources : exclues car le dictionnaire enrichi est exporte par source (US-19). A confirmer.
