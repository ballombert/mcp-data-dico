# Import/PreviewImport - US-11

Valider un document (fichier ou instantane d'operation) et calculer le diff avec le catalogue sans rien modifier. L'apercu est conserve en memoire (`PreviewStore`).

## Documentation

- US-11 story : [us.md](../../../../../docs/slices/R1/US-11-previsualiser-import/us.md)
- US-11 spec technique : [spec-technique.md](../../../../../docs/slices/R1/US-11-previsualiser-import/spec-technique.md)
- US-11 index slice : [README.md](../../../../../docs/slices/R1/US-11-previsualiser-import/README.md)

## Endpoints

- `POST /api/imports/preview` (multipart `file` ou JSON `snapshotOperationId`)
- `DELETE /api/imports/{previewId}`

## Fichiers

- `PreviewImportEndpoints.cs` : routes, limite de taille
- `PreviewImportHandler.cs` : validation, resolution de source, diff (`../ImportDiff.cs`)

## Interface

- `src/DataDico.Web/src/features/import/` : ImportView.vue, DiffTable.vue

## Tests

- [DataDico.Tests/Import/ImportTests.cs](../../../../../tests/DataDico.Tests/Import/ImportTests.cs) (PreviewImportTests)
