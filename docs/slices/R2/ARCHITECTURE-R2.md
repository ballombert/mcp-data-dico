# Architecture technique commune - R2 Dictionnaire maintenable

Statut : Prete. ADR appliques : 0003, 0004, 0005, 0009, 0010, 0012, 0013, 0015 (Proposee). Complete [ARCHITECTURE-R1](../R1/ARCHITECTURE-R1.md) (conventions, erreurs, limites et API R1 inchanges sauf mention). Les specs techniques des stories R2 referencent ce document au lieu de le repeter.

## Arborescence ajoutee

```text
src/DataDico/
  Shared/
    Catalog/
      Annotations/                  AnnotationState (valeurs, IsEmpty, egalite), DescriptionStatus, EnumValue
      BusinessRelationEntity.cs     + BusinessRelationColumnEntity.cs
      RelationStatusService.cs      recalcul valid/orphaned (BusinessRelations, ApplyImport)
      Migrations/<ts>_R2Annotations.cs
    Contract/
      DictionaryDocument.cs         types 1.1 (annotations, relations) ; SnapshotValidator etendu
    Http/
      ETags.cs                      lecture If-Match, ecriture ETag
    Sync/                           deplace et etendu depuis Features/Import (ADR-0015)
      PreviewStore.cs               (ex Features/Import/PreviewStore.cs)
      CatalogDiff.cs                (ex Features/Import/ImportDiff.cs) + changements structures
      AnnotationMerge.cs            conflits / ajouts d'annotations
      RelationMerge.cs              fusion des relations importees
      RetirementPolicy.cs           decision de retrait par perimetre
      RenamePlanner.cs              validation des associations de renommage
      ImportPlan.cs, ImportPlanner.cs  plan complet + empreinte
  Features/
    Catalog/Annotate/               US-16, US-17
    Relations/BusinessRelations/    US-18
    Export/ExportDictionary/        US-19
    Import/ResolveConflicts/        US-20
    Sync/SchemaDrift/               US-21
    Sync/RetiredObjects/            US-22, US-24
    Sync/RenameMapping/             US-23
src/DataDico.Web/src/features/
  catalog/  relations/  export/  import/  sync/
docs/contracts/datadico-1.1.schema.json, docs/contracts/examples/enriched-mysql.json, enriched-sqlserver.json
```

Justification `Shared/Sync` : le plan d'import est utilise par `Import/PreviewImport`, `Import/ApplyImport`, `Import/ResolveConflicts`, `Sync/SchemaDrift` et `Sync/RenameMapping` (ADR-0003 : code utilise par au moins deux slices, et une slice n'appelle pas le handler d'une autre). Le deplacement de `ImportDiff`/`PreviewStore` ne change aucun comportement R1 ; les tests R1 restent verts.

## Modele SQLite (migration `R2Annotations`)

| Table | Colonnes ajoutees | Regles |
|---|---|---|
| `Sources` | DescriptionStatus (texte, defaut `undocumented`), AnnotationVersion (long, defaut 1), AnnotatedAt | La migration passe a `documented` les sources dont `Description` est non vide. `Description` (R1) devient l'annotation de source. |
| `CatalogObjects` | Description (texte null), DescriptionStatus, Domain (texte null), IsIgnored (bool, defaut 0), AnnotationVersion, AnnotatedAt | Index (SourceId, Domain). |
| `CatalogColumns` | Description, DescriptionStatus, IsSensitive (bool, defaut 0), EnumValuesJson (`ToJson`, liste ordonnee `{value,label}`, defaut `[]`), AnnotationVersion, AnnotatedAt | |
| `BusinessRelations` (nouvelle) | Id (Guid), Key (texte GUID `N`), SourceId, FromObjectId, ToObjectId, Name (null), Description, Status (`valid`/`orphaned`), OrphanReasonsJson (`[]`), Version (long), CreatedAt, UpdatedAt | Key unique ; index (SourceId, Status), (FromObjectId), (ToObjectId) ; FK vers objets en `Restrict`. |
| `BusinessRelationColumns` (nouvelle) | RelationId, Ordinal (1..n), FromColumnId, ToColumnId | PK (RelationId, Ordinal) ; `Cascade` depuis la relation, `Restrict` vers les colonnes. |

`AnnotationVersion` et `Version` sont configures `IsConcurrencyToken()`. Aucun objet ni colonne n'est supprime physiquement (R1) : les FK vers eux restent valides.

## Annotations

- `DescriptionStatus` : `undocumented` (jamais documente), `documented` (texte 1..4000 apres `Trim`), `cleared` (efface volontairement, `Description = null`). Transitions autorisees : `undocumented -> documented|cleared`, `documented -> documented|cleared`, `cleared -> documented|cleared`. Retour a `undocumented` interdit (`invalid-description-transition`) : aucune ancienne annotation n'est reutilisee silencieusement.
- Annotation vide (`AnnotationState.IsEmpty`) : `undocumented`, pas de domaine, `IsIgnored=false`, `IsSensitive=false`, aucune enumeration.
- Annotation d'objet : description, `domain` (1..100, `Trim`, null autorise), `isIgnored`. Colonne : description, `isSensitive`, `enumValues` (0..500 couples ; `value` 1..200, unique en comparaison ordinale ; `label` 1..500). Source : description.
- Ecriture : `PUT` remplacement complet, `If-Match: "<annotationVersion>"` obligatoire. Reponse `ETag: "<nouvelle version>"`. `If-Match` absent ou `*` -> `428 if-match-required` ; version differente -> `409 annotation-conflict` avec extensions `current` (annotation courante) et `currentVersion`. Implementation : `OriginalValue` du jeton = version recue, `DbUpdateConcurrencyException` -> 409.
- Les commentaires natifs (`NativeComment`) ne sont ecrits que par l'import technique ; les annotations seulement par `Catalog/Annotate`, par l'import enrichi (fusion) et par le renommage (conservation de ligne). L'import technique ne modifie jamais `AnnotationVersion`.
- Aucune annotation ne declenche de lecture des sources (aucun appel `ISchemaIntrospector`).

## Relations metier

- Une relation relie deux objets de la meme source (`FromObjectId` peut egaler `ToObjectId`) par 1..32 paires ordonnees `(fromColumn, toColumn)` ; `description` 1..2000 obligatoire (explication de jointure), `name` 0..100.
- `RelationStatusService.Recompute(relationIds)` : `valid` si les deux objets sont `active` et toutes les colonnes des paires `active` ; sinon `orphaned` avec raisons (`from-object-retired`, `to-object-retired`, `column-retired:<schema>.<objet>.<colonne>`). Appele dans la meme transaction par toute ecriture touchant objets/colonnes (import, renommage) et par les ecritures de relation.
- Les relations orphelines restent visibles et editables ; elles ne seront pas exposees comme valides par MCP (R3).
- Distinction : `foreignKeys` / `referencedBy` (physiques, R1) et `businessRelations` (metier) sont des champs separes de la fiche objet.

## Contrat JSON 1.1 (`enriched-dictionary`)

Compatible ascendant : `formatVersion` `1.0` et `1.1` sont acceptes ; l'extraction continue de produire `1.0 technical-snapshot`. `enriched-dictionary` exige `>= 1.1`.

```json
{
  "formatVersion": "1.1",
  "kind": "enriched-dictionary",
  "generator": { "name": "DataDico", "version": "0.2.0" },
  "exportedAt": "2026-12-07T21:00:00Z",
  "extractedAt": null,
  "source": { "key": "3f6c...", "displayName": "CRM", "engine": "mysql", "database": null, "serverVersion": "8.4.3",
              "annotation": { "descriptionStatus": "documented", "description": "Gestion commerciale" } },
  "scope": { "schemas": ["dd_sales"], "complete": false, "warnings": [] },
  "objects": [{
    "schema": "dd_sales", "name": "orders", "kind": "table", "comment": null, "status": "active",
    "annotation": { "descriptionStatus": "documented", "description": "Commandes clients", "domain": "Ventes", "isIgnored": false },
    "columns": [{ "name": "status", "ordinal": 3, "...": "champs techniques 1.0", "status": "active",
                  "annotation": { "descriptionStatus": "documented", "description": "Etat", "isSensitive": false,
                                  "enumValues": [{ "value": "P", "label": "En preparation" }] } }],
    "primaryKey": null, "uniqueConstraints": [], "foreignKeys": [], "indexes": []
  }],
  "relations": [{
    "key": "9a1e...", "name": "commande-client", "description": "orders.customer_ref = customer.code",
    "status": "valid",
    "from": { "schema": "dd_sales", "name": "orders" }, "to": { "schema": "dd_crm", "name": "customer" },
    "columnPairs": [{ "from": "customer_ref", "to": "code" }]
  }]
}
```

- `annotation` est omis pour une annotation vide ; `status` des objets/colonnes (`active`/`retired`) n'existe qu'en `enriched-dictionary`.
- Identites portables (ADR-0005) : objets `(source.key, schema, name)`, colonnes `+ name`, relations `key`. Aucun identifiant SQLite n'est exporte.
- Exclus : hote, port, utilisateur, `secretRef`, secrets, chaine de connexion, `AnnotationVersion`, `AnnotatedAt`.
- Nouveaux codes de validation : `dangling-relation-reference`, `relation-column-not-in-object`, `relation-pair-incomplete`, `duplicate-relation-key`, `too-many-pairs`, `too-many-relations`, `too-many-enum-values`, `duplicate-enum-value`, `invalid-annotation`, `status-not-allowed` (champ `status` dans un `technical-snapshot`).

## Plan d'import (Shared/Sync)

`ImportPlanner.Build(document, catalogState, options)` produit un `ImportPlan` :

| Partie | technical-snapshot | enriched-dictionary |
|---|---|---|
| Objets absents | `added` | `added` (avec statut et annotations du document) |
| Objets presents | `modified`/`unchanged` + changements structures (US-21) | partie technique jamais modifiee ; ecarts signales `technical-mismatch` (non appliques) |
| Retraits / reactivations | `RetirementPolicy` (US-22, US-24) | jamais |
| Annotations | jamais modifiees | `AnnotationMerge` (US-20) |
| Relations | statut recalcule (US-22) | `RelationMerge` (US-19, US-20) + statut recalcule |
| Renommages | `RenamePlanner` (US-23) | refuses (`rename-not-supported-for-kind`) |

- `options` = resolutions de conflit et associations de renommage stockees dans l'apercu ; chaque modification incremente `previewVersion`.
- Empreinte du plan : hash SHA-256 des elements de diff, des choix et des versions (`Source.Revision`, `AnnotationVersion` et `Version` des entites lues). `POST /api/imports/{previewId}/apply` reconstruit le plan sous `BEGIN IMMEDIATE` et compare l'empreinte ; difference -> rollback, `409 preview-stale` avec `reason` (`revision-changed`, `annotation-changed`, `relation-changed`) et `items` concernes (max 100).
- Corps optionnel de `apply` : `{ "previewVersion": 3 }` ; different de la version courante -> `409 preview-changed`. Le frontend l'envoie toujours.
- Apres `409 preview-stale`, l'apercu est consomme (R1) ; le frontend relance l'apercu avec le meme fichier conserve en memoire et affiche que les choix ont ete reinitialises (local conserve par defaut).

## Politique de retrait (`RetirementPolicy`)

Un objet actif est retire seulement si : document `technical-snapshot`, `scope.complete = true`, schema de l'objet dans `scope.schemas`, objet de la source cible, absent du document et non source d'un renommage. Sinon il reste inchange et est compte dans `retirement.absentNotRetired` avec la raison (`incomplete-snapshot`, `enriched-dictionary`). Un schema du perimetre sans aucun objet dans le document produit l'avertissement `schema-emptied:<schema>`. Les colonnes absentes d'un objet present sont retirees (R1). Retrait et reactivation ne touchent jamais les annotations.

## API R2

| Methode | Route | Slice |
|---|---|---|
| GET, PUT | `/api/catalog/sources/{id}/annotation` | Catalog/Annotate |
| GET, PUT | `/api/catalog/objects/{id}/annotation` | Catalog/Annotate |
| GET, PUT | `/api/catalog/columns/{id}/annotation` | Catalog/Annotate |
| GET (etendu) | `/api/catalog/search`, `/api/catalog/objects/{id}` | Catalog/BrowseCatalog |
| GET, POST | `/api/relations` | Relations/BusinessRelations |
| GET, PUT, DELETE | `/api/relations/{id}` | Relations/BusinessRelations |
| GET | `/api/sources/{id}/dictionary` | Export/ExportDictionary |
| GET | `/api/imports/{previewId}/conflicts` | Import/ResolveConflicts |
| PUT | `/api/imports/{previewId}/resolutions` | Import/ResolveConflicts |
| GET | `/api/imports/{previewId}/changes` | Sync/SchemaDrift |
| PUT | `/api/imports/{previewId}/renames` | Sync/RenameMapping |
| POST (etendu) | `/api/imports/preview`, `/api/imports/{previewId}/apply` | Import/PreviewImport, Import/ApplyImport |

Changement R1 : `PUT /api/sources/{id}` (DeclareSource) ignore desormais `description` ; la description de source s'edite par `Catalog/Annotate` (versionnee). `POST` l'accepte toujours a la creation (`documented` si non vide).

## Limites ajoutees (`DataDico:Limits`)

| Limite | Defaut |
|---|---|
| Description (source, objet, colonne) | 4000 caracteres |
| Domaine | 100 caracteres |
| Valeurs d'enumeration par colonne / valeur / libelle | 500 / 200 / 500 |
| Paires par relation | 32 |
| Description / nom de relation | 2000 / 100 |
| Relations par document | 20 000 |
| Resolutions par requete | 5 000 |
| Renommages par apercu | 500 |
| Valeurs avant/apres d'un changement | 500 caracteres (tronquees avec `truncated: true`) |

## Frontend

- `features/catalog` : `AnnotationEditor.vue`, `ColumnAnnotationDialog.vue`, `EnumValuesEditor.vue`, `annotationsApi.ts` (gestion `ETag`/`If-Match`, dialogue de conflit 409).
- `features/relations` : `RelationsPanel.vue`, `RelationForm.vue`, `relationsApi.ts`.
- `features/export` : `ExportDictionaryButton.vue`.
- `features/import` : `ConflictsTable.vue` (integre a `ImportView.vue`).
- `features/sync` : `DriftDetails.vue`, `RetirementSummary.vue`, `RenameMappingPanel.vue`.
- Le client HTTP (`api/client.ts`) expose `etag` de la reponse et accepte un en-tete `If-Match`.

## Securite et confidentialite

- Les annotations et enumerations sont saisies par l'utilisateur : rappel affiche dans l'editeur de ne pas y placer de donnees personnelles ni de secrets (EF-14). Leur contenu n'est jamais journalise (seuls type d'entite, identifiant et version).
- Aucune lecture de donnees metier ; aucune connexion source pour annoter, exporter, previsualiser ou appliquer.
- Toutes les mutations passent par `LocalRequestGuard` (ADR-0009).

## Strategie de test

Identique a R1. Ajouts : `CatalogFixtureBuilder` (tests) pour creer sources/objets/colonnes/annotations/relations directement en SQLite ; deux `DataDicoFactory` sur deux repertoires pour les allers-retours export/import ; `ThrowingIntrospector` (echoue si appele) pour prouver l'absence de connexion source.
