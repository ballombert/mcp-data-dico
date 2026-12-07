# Extraction/ExtractSchema - US-08

Lancer en arriere-plan l'extraction des metadonnees (requetes catalogue uniquement) sur le perimetre choisi ; l'instantane est valide contre le contrat 1.0.

## Documentation

- US-08 story : [us.md](../../../../../docs/slices/R1/US-08-extraire-metadonnees/us.md)
- US-08 spec technique : [spec-technique.md](../../../../../docs/slices/R1/US-08-extraire-metadonnees/spec-technique.md)
- US-08 index slice : [README.md](../../../../../docs/slices/R1/US-08-extraire-metadonnees/README.md)

## Endpoints

- `POST /api/sources/{id}/extractions` -> 202 `{ operationId }`

## Fichiers

- `ExtractSchemaEndpoints.cs` : route, controle du perimetre
- `ExtractSchemaHandler.cs` : introspection, validation, stockage de l'instantane

## Interface

- `src/DataDico.Web/src/features/sources/` : ScopePicker.vue (bouton Extraire)

## Tests

- [DataDico.Tests/Extraction/ExtractSchemaTests.cs](../../../../../tests/DataDico.Tests/Extraction/ExtractSchemaTests.cs)
- [DataDico.IntegrationTests/MySqlIntrospectorTests.cs](../../../../../tests/DataDico.IntegrationTests/MySqlIntrospectorTests.cs)
- [DataDico.IntegrationTests/SqlServerIntrospectorTests.cs](../../../../../tests/DataDico.IntegrationTests/SqlServerIntrospectorTests.cs)
