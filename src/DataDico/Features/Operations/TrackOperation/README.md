# Operations/TrackOperation - US-09, US-36

Suivre l'etat, l'etape et les compteurs d'une operation, l'annuler, et diagnostiquer un echec (code, etape, correlationId).

## Documentation

- US-09 story : [us.md](../../../../../docs/slices/R1/US-09-suivre-annuler-extraction/us.md)
- US-09 spec technique : [spec-technique.md](../../../../../docs/slices/R1/US-09-suivre-annuler-extraction/spec-technique.md)
- US-09 index slice : [README.md](../../../../../docs/slices/R1/US-09-suivre-annuler-extraction/README.md)
- US-36 story : [us.md](../../../../../docs/slices/R1/US-36-diagnostiquer-operations/us.md)
- US-36 spec technique : [spec-technique.md](../../../../../docs/slices/R1/US-36-diagnostiquer-operations/spec-technique.md)
- US-36 index slice : [README.md](../../../../../docs/slices/R1/US-36-diagnostiquer-operations/README.md)

## Endpoints

- `GET /api/operations`, `GET /api/operations/{id}`
- `POST /api/operations/{id}/cancel`

## Fichiers

- `TrackOperationEndpoints.cs` : routes ; le registre est dans `Shared/Operations/OperationRegistry.cs`

## Interface

- `src/DataDico.Web/src/features/operations/` : OperationsView.vue, OperationDetail.vue (sondage 1 s)

## Tests

- [DataDico.Tests/Shared/SharedUnitTests.cs](../../../../../tests/DataDico.Tests/Shared/SharedUnitTests.cs) (OperationRegistryTests)
- [DataDico.Tests/Extraction/ExtractSchemaTests.cs](../../../../../tests/DataDico.Tests/Extraction/ExtractSchemaTests.cs)
