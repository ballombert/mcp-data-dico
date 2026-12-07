# Spec technique - US-11 - Previsualiser un import hors ligne

| Champ | Valeur |
|---|---|
| Story | [US-11](./us.md) |
| Increment | R1 |
| Statut | Prete |
| ADR | 0005, 0010 |
| Architecture commune | [ARCHITECTURE-R1](../ARCHITECTURE-R1.md) |
| Slice code | `src/DataDico/Features/Import/PreviewImport` |

## Fichiers

- `Features/Import/PreviewImport/PreviewImportEndpoints.cs`, `PreviewImportHandler.cs`.
- `Features/Import/ImportDiff.cs` (partage du domaine Import) : calcul du diff document / catalogue.
- `Features/Import/PreviewStore.cs` : apercus en memoire (max 20, TTL 30 min).
- `Shared/Contract/SnapshotValidator.cs`.
- Frontend : `features/import/ImportView.vue`, `DiffTable.vue`.

## Contrat

`POST /api/imports/preview` :
- `multipart/form-data` avec `file` (limite 50 Mo, `413 file-too-large`), ou
- `application/json` `{ "snapshotOperationId": "…" }` (instantane d'une extraction reussie),
- champs optionnels `resolution` (`create`|`associate`) et `targetSourceId` (voir US-13).

Reponse 200 :

```json
{ "previewId": "…", "status": "ready",
  "document": { "kind": "technical-snapshot", "sourceKey": "…", "sourceName": "CRM", "engine": "mysql",
                "schemas": ["dd_sales"], "complete": true, "objectCount": 12, "extractedAt": "…" },
  "target": { "sourceId": "…", "displayName": "CRM", "match": "key", "revision": 3 },
  "candidates": [],
  "diff": { "added": 2, "modified": 1, "retired": 0, "reactivated": 0, "unchanged": 9,
            "items": [{ "change": "modified", "schema": "dd_sales", "name": "orders", "kind": "table",
                        "details": ["column-added:status", "index-changed:ix_date"] }], "truncated": false },
  "warnings": [] }
```

`status` vaut `source-resolution-required` (US-13) quand la source est inconnue et qu'aucune resolution n'est fournie ; `diff` est alors null.

Erreurs : `400 invalid-document` avec `errors[]` (`path`, `code`) ; codes : `invalid-json`, `unsupported-format-version`, `unsupported-kind`, `missing-field`, `invalid-value`, `duplicate-object`, `duplicate-column`, `unknown-column-reference`, `fk-column-count-mismatch`, `dangling-reference`, `object-outside-scope`, `too-many-objects`, `too-many-columns` ; `400 engine-mismatch` ; `404 snapshot-not-available`.

## Diff

- Identite objet `(schema, name)` ordinale, au sein de la source cible.
- `added` : absent du catalogue ; `modified` : partie technique differente (kind, commentaire, colonnes et leurs attributs, PK, UK, FK, index) avec details ; `reactivated` : objet `retired` present dans le document ; `retired` : objet actif du catalogue, dans `scope.schemas`, absent du document, uniquement si `complete=true` ; `unchanged` sinon.
- Document `complete=false` : aucun retrait calcule, avertissement `incomplete-snapshot-no-retirement`.
- Aucune connexion a une source ; aucune ecriture SQLite.

## Tests

| Critere | Test |
|---|---|
| CA1 apercu hors ligne | `PreviewImportTests.Preview_of_file_shows_changes_without_writing` (source sans configuration, empreinte SQLite identique, introspecteur factice qui echoue si appele). |
| CA2 document invalide bloque | `SnapshotValidatorTests` (une theorie par code d'erreur) ; `PreviewImportTests.Too_large_file_returns_413`, `Unknown_major_version_returns_400`. |
| Diff | `ImportDiffTests` : ajout, modification de colonne, index, retrait seulement dans le perimetre, document incomplet. |
