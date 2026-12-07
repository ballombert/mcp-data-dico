# Extraction/ExportSnapshot - US-10

Telecharger le JSON de l'instantane produit par une operation reussie (contrat `docs/contracts/datadico-snapshot-1.0.schema.json`).

## Documentation

- US-10 story : [us.md](../../../../../docs/slices/R1/US-10-exporter-instantane/us.md)
- US-10 spec technique : [spec-technique.md](../../../../../docs/slices/R1/US-10-exporter-instantane/spec-technique.md)
- US-10 index slice : [README.md](../../../../../docs/slices/R1/US-10-exporter-instantane/README.md)

## Endpoints

- `GET /api/operations/{id}/snapshot`

## Fichiers

- `ExportSnapshotEndpoints.cs` : route, nom de fichier `datadico-<source>-<horodatage>.json`

## Interface

- `src/DataDico.Web/src/features/operations/` : OperationDetail.vue (Telecharger le JSON)

## Tests

- [DataDico.Tests/Extraction/ExtractSchemaTests.cs](../../../../../tests/DataDico.Tests/Extraction/ExtractSchemaTests.cs)
- [DataDico.Tests/Contract/ContractSchemaTests.cs](../../../../../tests/DataDico.Tests/Contract/ContractSchemaTests.cs)
