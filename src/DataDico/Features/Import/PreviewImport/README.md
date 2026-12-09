# Import/PreviewImport - US-11

Valider un document (fichier ou instantane d'operation) et calculer le diff avec le catalogue sans rien modifier. L'apercu est conserve en memoire (`PreviewStore`).

## Documentation

- US-11 story : [us.md](../../../../../docs/slices/R1/US-11-previsualiser-import/us.md)
- US-11 spec technique : [spec-technique.md](../../../../../docs/slices/R1/US-11-previsualiser-import/spec-technique.md)
- US-11 index slice : [README.md](../../../../../docs/slices/R1/US-11-previsualiser-import/README.md)
- US-45 filtres : [us.md](../../../../../docs/slices/R6/US-45-filtrer-tableaux/us.md) · [spec-technique.md](../../../../../docs/slices/R6/US-45-filtrer-tableaux/spec-technique.md)
- US-46 tri : [us.md](../../../../../docs/slices/R6/US-46-trier-tableaux/us.md) · [spec-technique.md](../../../../../docs/slices/R6/US-46-trier-tableaux/spec-technique.md)

## Endpoints

- `POST /api/imports/preview` (multipart `file` ou JSON `snapshotOperationId`)
- `DELETE /api/imports/{previewId}`

## Fichiers

- `PreviewImportEndpoints.cs` : routes, limite de taille
- `PreviewImportHandler.cs` : validation, resolution de source, diff (`../ImportDiff.cs`)

## Interface

- `src/DataDico.Web/src/features/import/` : ImportView.vue, DiffTable.vue

`DiffTable.vue` distingue les compteurs globaux du resultat filtre et interroge le diff stocke par pages (objet, nature, type), avec tri serveur avant pagination. Le resume initial tronque a 500 lignes est signale sans pretendre que le diff complet manque lorsque l'apercu le conserve encore ; les pages sont bornees a 500 (25 par defaut), les recherches a 200 caracteres et l'apercu expire apres 30 minutes ou peut etre evince au-dela de 20 apercus.

## Tests

- [DataDico.Tests/Import/ImportTests.cs](../../../../../tests/DataDico.Tests/Import/ImportTests.cs) (PreviewImportTests)
