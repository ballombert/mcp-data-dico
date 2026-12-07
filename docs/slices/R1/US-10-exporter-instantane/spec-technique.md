# Spec technique - US-10 - Exporter un instantane technique

| Champ | Valeur |
|---|---|
| Story | [US-10](./us.md) |
| Increment | R1 |
| Statut | Prete |
| ADR | 0005 |
| Architecture commune | [ARCHITECTURE-R1](../ARCHITECTURE-R1.md) |
| Slice code | `src/DataDico/Features/Extraction/ExportSnapshot` |

## Fichiers

- `Features/Extraction/ExportSnapshot/ExportSnapshotEndpoints.cs`.
- `Shared/Contract/SnapshotDocument.cs`, `SnapshotJson.cs` (options de serialisation).
- `docs/contracts/datadico-snapshot-1.0.schema.json`, `docs/contracts/examples/mysql.json`, `sqlserver.json`.
- Frontend : bouton *Telecharger le JSON* dans `OperationDetail.vue`.

## Contrat

`GET /api/operations/{id}/snapshot` -> 200 `application/json`, `Content-Disposition: attachment; filename="datadico-<libelle-normalise>-<yyyyMMdd-HHmmss>.json"` ; 404 `snapshot-not-available` si l'operation n'a pas reussi ou que le fichier a ete supprime.

## Regles

- Le fichier est servi tel qu'ecrit par l'extraction ; aucune lecture ni ecriture de SQLite.
- `source` contient uniquement `key`, `displayName`, `engine`, `database`, `serverVersion` : ni hote, ni utilisateur, ni `secretRef`, ni secret.
- Les instantanes de plus de 7 jours sont purges au demarrage.

## Tests

| Critere | Test |
|---|---|
| CA1 contenu conforme | `ExportSnapshotTests.Downloaded_snapshot_matches_schema` (validation par JSON Schema avec `JsonSchema.Net`) ; `ContractSchemaTests.Examples_are_valid`. |
| CA2 SQLite inchange, pas de secret | `ExportSnapshotTests.Export_does_not_change_catalog` (empreinte des tables avant/apres) ; `ExportSnapshotTests.Snapshot_contains_no_host_user_or_secret`. |
