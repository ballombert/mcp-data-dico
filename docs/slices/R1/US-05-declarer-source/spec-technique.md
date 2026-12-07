# Spec technique - US-05 - Declarer une source

| Champ | Valeur |
|---|---|
| Story | [US-05](./us.md) |
| Increment | R1 |
| Statut | Prete |
| ADR | 0005, 0008 |
| Architecture commune | [ARCHITECTURE-R1](../ARCHITECTURE-R1.md) |
| Slice code | `src/DataDico/Features/Sources/DeclareSource` |

## Fichiers

- `Features/Sources/DeclareSource/DeclareSourceEndpoints.cs`, `SourceRequest.cs`, `SourceResponse.cs`, `SourceRequestValidator.cs`.
- `Shared/Catalog/SourceEntity.cs`.
- Frontend : `features/sources/SourcesView.vue`, `SourceForm.vue`, `sourcesApi.ts`.

## Contrats

`SourceRequest` : `displayName` (1..100, requis), `description` (0..2000), `engine` (`mysql`|`sqlserver`, requis), `host` (1..255), `port` (1..65535, optionnel), `database` (0..128 ; requis pour `sqlserver`), `username` (1..128), `secretRef` (`^[A-Za-z0-9._-]{1,64}$`), `encrypt` (bool, defaut true), `trustServerCertificate` (bool, defaut false).

`SourceResponse` : champs ci-dessus + `id`, `key`, `connectionStatus` (`configured` si host+username+secretRef renseignes, sinon `not-configured`), `secretAvailable` (bool, le secret est resolu sans etre expose), `revision`, `createdAt`, `updatedAt`, `lastImportedAt`, `objectCount`.

| Route | Succes | Erreurs |
|---|---|---|
| `GET /api/sources` | 200 liste triee par libelle | - |
| `POST /api/sources` | 201 + `Location` | 400 `validation-failed` |
| `GET /api/sources/{id}` | 200 | 404 `source-not-found` |
| `PUT /api/sources/{id}` | 200 | 400, 404, 409 `engine-change-forbidden` si des objets existent |

## Regles

- `id` (Guid) et `key` (Guid au format `N`) generes a la creation ; ni l'un ni l'autre ne changent ensuite.
- Aucun champ `password` n'est accepte : un corps contenant `password` ou `connectionString` est refuse (`400 secret-in-request`).
- Modifier libelle, hote, utilisateur ou `secretRef` ne touche ni `key` ni les objets.

## Tests

| Critere | Test |
|---|---|
| CA1 identite stable, secret absent | `DeclareSourceTests.Create_returns_stable_identity_without_secret` ; `DeclareSourceTests.Request_with_password_is_rejected` ; lecture brute du fichier `catalog.db` sans le secret de test. |
| CA2 changement sans duplication | `DeclareSourceTests.Update_label_and_secretRef_keeps_key_and_objects` (objets importes puis PUT). |
| Bornes | `SourceRequestValidatorTests` (theorie : longueurs, port, secretRef, database requis pour sqlserver). |
