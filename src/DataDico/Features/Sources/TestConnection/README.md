# Sources/TestConnection - US-06

Tester la connexion et le droit de lire les metadonnees ; l'erreur du pilote est traduite en categorie stable sans message brut.

## Documentation

- US-06 story : [us.md](../../../../../docs/slices/R1/US-06-tester-connexion/us.md)
- US-06 spec technique : [spec-technique.md](../../../../../docs/slices/R1/US-06-tester-connexion/spec-technique.md)
- US-06 index slice : [README.md](../../../../../docs/slices/R1/US-06-tester-connexion/README.md)

## Endpoints

- `POST /api/sources/{id}/test`

## Fichiers

- `TestConnectionEndpoints.cs` : route
- `TestConnectionHandler.cs` : appel de l'introspecteur, `ConnectionTestResponse`

## Interface

- `src/DataDico.Web/src/features/sources/` : ConnectionTestResult.vue

## Tests

- [DataDico.Tests/Sources/TestConnectionTests.cs](../../../../../tests/DataDico.Tests/Sources/TestConnectionTests.cs)
- [DataDico.Tests/Shared/SharedUnitTests.cs](../../../../../tests/DataDico.Tests/Shared/SharedUnitTests.cs) (SourceErrorTests)
- [DataDico.IntegrationTests/MySqlIntrospectorTests.cs](../../../../../tests/DataDico.IntegrationTests/MySqlIntrospectorTests.cs)
- [DataDico.IntegrationTests/SqlServerIntrospectorTests.cs](../../../../../tests/DataDico.IntegrationTests/SqlServerIntrospectorTests.cs)
