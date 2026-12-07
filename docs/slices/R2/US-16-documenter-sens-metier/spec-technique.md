# Spec technique - US-16 - Documenter le sens metier

| Champ | Valeur |
|---|---|
| Story | [US-16](./us.md) |
| Increment | R2 |
| Statut | Prete |
| ADR | 0003, 0004, 0009, 0015 (Proposee) |
| Architecture commune | [ARCHITECTURE-R2](../ARCHITECTURE-R2.md) |
| Slice code | `src/DataDico/Features/Catalog/Annotate` |

## Fichiers

- `Features/Catalog/Annotate/AnnotateEndpoints.cs` : routes source / objet / colonne.
- `Features/Catalog/Annotate/AnnotateHandler.cs` : lecture, validation, ecriture versionnee.
- `Features/Catalog/Annotate/AnnotationRequests.cs` (`SourceAnnotationRequest`, `ObjectAnnotationRequest`, `ColumnAnnotationRequest`), `AnnotationResponses.cs`, `AnnotationValidator.cs`, `README.md`.
- `Shared/Catalog/Annotations/AnnotationState.cs`, `DescriptionStatus.cs` (utilises par Annotate, BrowseCatalog, ExportDictionary, Shared/Sync).
- `Shared/Catalog/Entities.cs` + `CatalogDbContext.cs` : nouvelles proprietes ; migration `R2Annotations` (voir architecture).
- `Shared/Http/ETags.cs` : `TryReadIfMatch(HttpRequest, out long)`, `SetETag(HttpResponse, long)`.
- Modifies : `Features/Catalog/BrowseCatalog/SearchCatalogHandler.cs`, `GetObjectHandler.cs` (annotations, recherche, filtres) ; `Features/Sources/DeclareSource/DeclareSourceEndpoints.cs` (`PUT` ignore `description`, `SourceResponse` ajoute `descriptionStatus`, `annotationVersion`).

## Contrats

Requete objet (remplacement complet) :

```json
{ "descriptionStatus": "documented", "description": "Commandes clients validees", "domain": "Ventes", "isIgnored": false }
```

- `descriptionStatus` requis (`undocumented`|`documented`|`cleared`) ; `description` requise et 1..4000 apres `Trim` si `documented`, doit etre `null` sinon ; `domain` 1..100 apres `Trim` ou `null` (chaine vide -> `null`).
- Source : `{ descriptionStatus, description }`. Colonne : voir US-17 (meme route, memes regles de description).

Reponse 200 (`GET` et `PUT`) + `ETag: "<annotationVersion>"` :

```json
{ "target": { "type": "object", "id": 42, "qualifiedName": "dd_sales.orders" },
  "annotation": { "descriptionStatus": "documented", "description": "Commandes clients validees", "domain": "Ventes", "isIgnored": false },
  "nativeComment": "Commandes", "annotationVersion": 4, "annotatedAt": "2026-12-07T21:00:00Z" }
```

`<type>` : `sources`, `objects` ou `columns`.

| Route | Succes | Erreurs |
|---|---|---|
| `GET /api/catalog/<type>/{id}/annotation` | 200 + ETag | 404 `source-not-found` / `object-not-found` / `column-not-found` |
| `PUT /api/catalog/<type>/{id}/annotation` | 200 + ETag | 400 `validation-failed` (`errors[]` : `description-required`, `description-too-long`, `description-not-allowed`, `domain-too-long`), 400 `invalid-description-transition`, 404, 428 `if-match-required`, 409 `annotation-conflict` (extensions `current`, `currentVersion`) |

Extensions de `BrowseCatalog` :

- `GET /api/catalog/objects/{id}` : `annotation` + `annotationVersion` pour l'objet et chaque colonne ; `nativeComment` reste un champ distinct.
- `GET /api/catalog/search` : `q` recherche aussi `Description` et `Domain` (meme echappement `LIKE`) ; nouveau parametre `domain` (egalite ordinale) ; `filter` accepte `all`, `undocumented` (actifs dont `DescriptionStatus <> documented`), `cleared`, `retired`, `ignored` ; items enrichis de `descriptionStatus`, `domain`, `isIgnored`, `summarySource` (`annotation` si documente, sinon `native`).

## Donnees

Colonnes `Description`, `DescriptionStatus`, `Domain`, `AnnotationVersion`, `AnnotatedAt` (objets), `DescriptionStatus`, `AnnotationVersion`, `AnnotatedAt` (sources ; `Description` R1 reutilisee), `Description`, `DescriptionStatus`, `AnnotationVersion`, `AnnotatedAt` (colonnes). Aucun changement de contrat JSON dans cette story (export : US-19).

## Regles

1. Lire l'entite (`AsTracking`), 404 si absente. Les entites retirees restent annotables.
2. `If-Match` lu par `ETags` ; absent ou `*` -> 428.
3. Valider la requete et la transition (`ARCHITECTURE-R2` : retour a `undocumented` interdit depuis `documented`/`cleared`).
4. Fixer `Entry.Property(AnnotationVersion).OriginalValue = ifMatch`, appliquer les valeurs, `AnnotationVersion = ifMatch + 1`, `AnnotatedAt = now`. Si le contenu est identique a l'etat courant : 200 sans ecriture, version inchangee.
5. `SaveChanges` ; `DbUpdateConcurrencyException` -> recharger et renvoyer 409 `annotation-conflict` avec l'etat courant.
6. Jamais d'ecriture de `NativeComment`, de champs techniques ni de `Source.Revision`.

Effacement : `descriptionStatus: cleared` met `Description = null`. La recherche et le filtre `undocumented` refletent immediatement l'etat ; l'ancien texte n'est conserve nulle part.

## Frontend

- `features/catalog/AnnotationEditor.vue` : description (zone de texte + bouton *Effacer la description*), domaine ; commentaire natif affiche en lecture seule a cote, libelle *Commentaire natif (source)*.
- `features/catalog/annotationsApi.ts` : `get`/`put` avec `ETag`/`If-Match` ; sur 409, dialogue affichant la version courante et proposant *Recharger* (aucun ecrasement automatique).
- `ObjectView.vue` : bloc annotation objet, edition par colonne ; `CatalogView.vue` : filtres `Non documentes`, `Descriptions effacees`, `Ignores`, `Domaine`, badge de statut de description.
- `SourcesView.vue` : description de source editee via `AnnotationEditor` (type `source`).

## Securite

Rappel EF-14 dans l'editeur ; contenu des annotations jamais journalise ; mutations protegees par `LocalRequestGuard`.

## Tests

| Critere | Test |
|---|---|
| CA1 description et domaine conserves separement du commentaire natif | `AnnotateTests.Object_annotation_persists_separately_from_native_comment` (PUT puis GET objet : `annotation.description`, `domain` et `nativeComment` distincts) ; `AnnotateTests.Technical_reimport_keeps_annotation_and_updates_native_comment` (import d'un instantane avec commentaire change). |
| CA2 edition/effacement visibles dans recherche et filtres, sans reutilisation | `AnnotateTests.Clear_description_shows_in_undocumented_and_cleared_filters` ; `AnnotateTests.Search_matches_new_description_not_old` (ancien mot introuvable, nouveau trouve) ; `AnnotateTests.Cannot_return_to_undocumented_after_clear` ; `AnnotateTests.Source_and_column_descriptions_can_be_edited_and_cleared` (theorie par type d'entite). |
| Concurrence | `AnnotateTests.Missing_if_match_returns_428` ; `AnnotateTests.Stale_if_match_returns_409_with_current` (deux PUT avec la meme version). |
| Bornes | `AnnotationValidatorTests` (theorie : 4000/4001 caracteres, domaine 100/101, description non nulle avec `cleared`, espaces seuls). |
| R1 inchange | `DeclareSourceTests.Put_ignores_description_since_R2` ; tests `BrowseCatalogTests` R1 verts (filtre `undocumented` mis a jour pour s'appuyer sur `DescriptionStatus`). |

## Hors perimetre

Enumerations et indicateurs (US-17) ; export (US-19) ; historique des versions d'annotation ; liste de domaines geree (texte libre) ; recherche dans les descriptions de colonnes.

## Questions ouvertes

- Le filtre `undocumented` R1 se basait sur l'absence de commentaire natif ; R2 le base sur l'annotation humaine seule (un objet commente nativement mais non annote est *non documente*). A confirmer par le referent metier.
