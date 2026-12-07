# Spec technique - US-06 - Tester la connexion et les droits

| Champ | Valeur |
|---|---|
| Story | [US-06](./us.md) |
| Increment | R1 |
| Statut | Prete |
| ADR | 0006, 0008 |
| Architecture commune | [ARCHITECTURE-R1](../ARCHITECTURE-R1.md) |
| Slice code | `src/DataDico/Features/Sources/TestConnection` |

## Fichiers

- `Features/Sources/TestConnection/TestConnectionEndpoints.cs`, `TestConnectionHandler.cs`.
- `Shared/Introspection/ISchemaIntrospector.cs`, `IntrospectorFactory.cs`, `ConnectionSettings.cs`, `SourceError.cs` (`SourceException` + categorisation par moteur), `MySql/MySqlIntrospector.cs`, `SqlServer/SqlServerIntrospector.cs`.
- Frontend : bouton *Tester* dans `SourcesView.vue`, `ConnectionTestResult.vue`.

## Contrat

`POST /api/sources/{id}/test` -> 200 :

```json
{ "ok": false, "category": "authentication-failed", "message": "Authentification refusee par le serveur.",
  "providerErrorCode": 1045, "serverVersion": null,
  "introspection": { "canListSchemas": false, "visibleSchemaCount": 0 } }
```

Le test reussi contient `ok: true`, `serverVersion`, `introspection.canListSchemas`, `visibleSchemaCount`. Une source `not-configured` ou sans secret renvoie `ok:false` avec la categorie correspondante, sans tentative reseau.

## Algorithme

1. Resoudre la configuration et le secret (`SecretResolver`).
2. `ISchemaIntrospector.TestAsync` : ouvrir la connexion (timeout 10 s), lire la version, executer la requete de liste des schemas.
3. Categoriser les exceptions :
   - MySQL : 1045 -> `authentication-failed` ; 1042 / socket -> `unreachable` ; 1044 -> `insufficient-permissions` ; 1049 -> `database-unavailable` ; timeout -> `timeout`.
   - SQL Server : 18456 -> `authentication-failed` ; 4060 -> `database-unavailable` ; -2 -> `timeout` ; 2, 53, 40, 10060, 10061, 11001 et erreurs socket -> `unreachable` ; 229, 230, 262, 297, 300 -> `insufficient-permissions`.
4. Aucun schema, objet ou catalogue n'est importe.

## Tests

| Critere | Test |
|---|---|
| CA1 serveur + introspection distingues | `MySqlIntrospectorTests.Test_reports_version_and_visible_schemas`, `SqlServerIntrospectorTests.Test_reports_version_and_visible_schemas` (integration) ; `TestConnectionTests.Test_does_not_modify_catalog` (API, introspecteur factice). |
| CA2 categories sans secret | Integration par moteur : `Wrong_password_is_authentication_failed`, `Unknown_host_is_unreachable` ; API : `TestConnectionTests.Error_response_never_contains_secret` ; unitaire `SourceErrorTests` (table numero -> categorie). |
