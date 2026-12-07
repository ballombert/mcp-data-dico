# Import/ApplyImport - US-12, US-14

Appliquer un apercu en une transaction unique : ajout, modification, retrait, reactivation ; idempotent, refuse si le catalogue a change (409 `preview-stale`).

## Documentation

- US-12 story : [us.md](../../../../../docs/slices/R1/US-12-import-atomique/us.md)
- US-12 spec technique : [spec-technique.md](../../../../../docs/slices/R1/US-12-import-atomique/spec-technique.md)
- US-12 index slice : [README.md](../../../../../docs/slices/R1/US-12-import-atomique/README.md)
- US-14 story : [us.md](../../../../../docs/slices/R1/US-14-reimporter-sans-doublon/us.md)
- US-14 spec technique : [spec-technique.md](../../../../../docs/slices/R1/US-14-reimporter-sans-doublon/spec-technique.md)
- US-14 index slice : [README.md](../../../../../docs/slices/R1/US-14-reimporter-sans-doublon/README.md)

## Endpoints

- `POST /api/imports/{previewId}/apply`

## Fichiers

- `ApplyImportEndpoints.cs` : route
- `ApplyImportHandler.cs` : transaction, controle de revision, commit non annulable

## Interface

- `src/DataDico.Web/src/features/import/` : ImportView.vue (Appliquer / Abandonner)

## Tests

- [DataDico.Tests/Import/ImportTests.cs](../../../../../tests/DataDico.Tests/Import/ImportTests.cs) (ApplyImportTests)
- [DataDico.Tests/Import/ApplyImportAtomicityTests.cs](../../../../../tests/DataDico.Tests/Import/ApplyImportAtomicityTests.cs)
- [DataDico.Tests/Import/ResolveSourceTests.cs](../../../../../tests/DataDico.Tests/Import/ResolveSourceTests.cs) (ReimportTests)
