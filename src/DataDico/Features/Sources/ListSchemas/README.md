# Sources/ListSchemas - US-07

Lister les schemas visibles d'une source avec l'indicateur de completude prouvee, pour choisir le perimetre d'extraction.

## Documentation

- US-07 story : [us.md](../../../../../docs/slices/R1/US-07-perimetre-extraction/us.md)
- US-07 spec technique : [spec-technique.md](../../../../../docs/slices/R1/US-07-perimetre-extraction/spec-technique.md)
- US-07 index slice : [README.md](../../../../../docs/slices/R1/US-07-perimetre-extraction/README.md)

## Endpoints

- `GET /api/sources/{id}/schemas`

## Fichiers

- `ListSchemasEndpoints.cs` : route et traduction des erreurs (409 non configuree, 502 source)

## Interface

- `src/DataDico.Web/src/features/sources/` : ScopePicker.vue

## Tests

- [DataDico.Tests/Extraction/ExtractSchemaTests.cs](../../../../../tests/DataDico.Tests/Extraction/ExtractSchemaTests.cs)
- [DataDico.IntegrationTests/MySqlIntrospectorTests.cs](../../../../../tests/DataDico.IntegrationTests/MySqlIntrospectorTests.cs)
- [DataDico.IntegrationTests/SqlServerIntrospectorTests.cs](../../../../../tests/DataDico.IntegrationTests/SqlServerIntrospectorTests.cs)
