# Sources/DeclareSource - US-05

Declarer, lister et modifier une source MySQL ou SQL Server. Seule une reference de secret est stockee, jamais le mot de passe.

## Documentation

- US-05 story : [us.md](../../../../../docs/slices/R1/US-05-declarer-source/us.md)
- US-05 spec technique : [spec-technique.md](../../../../../docs/slices/R1/US-05-declarer-source/spec-technique.md)
- US-05 index slice : [README.md](../../../../../docs/slices/R1/US-05-declarer-source/README.md)

## Endpoints

- `GET /api/sources`, `GET /api/sources/{id}`
- `POST /api/sources`, `PUT /api/sources/{id}`

## Fichiers

- `DeclareSourceEndpoints.cs` : routes
- `SourceRequest.cs` / `SourceRequestValidator.cs` : saisie et validation (erreurs par champ)
- `SourceResponse.cs` : statut `configured`/`not-configured`, disponibilite du secret

## Interface

- `src/DataDico.Web/src/features/sources/` : SourcesView.vue, SourceForm.vue

## Tests

- [DataDico.Tests/Sources/DeclareSourceTests.cs](../../../../../tests/DataDico.Tests/Sources/DeclareSourceTests.cs)
