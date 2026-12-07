# Contrats d'echange

| Fichier | Description |
|---|---|
| [datadico-snapshot-1.0.schema.json](./datadico-snapshot-1.0.schema.json) | JSON Schema de l'instantane technique 1.0 (ADR-0005). |
| [examples/mysql.json](./examples/mysql.json) | Exemple extrait de la base de test MySQL (`dd_sales`). |
| [examples/sqlserver.json](./examples/sqlserver.json) | Exemple extrait de la base de test SQL Server (`sales`). |

Le schema est verifie par `ContractSchemaTests` et par chaque export (`ExportSnapshotTests`).
Les exemples sont regeneres par les tests d'integration quand `DATADICO_WRITE_EXAMPLES=1`.
