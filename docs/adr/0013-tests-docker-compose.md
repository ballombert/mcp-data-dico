# ADR-0013 - Tests executes dans Docker Compose

- Statut : Acceptee
- Date : 2026-12-07

## Decision

- `docker-compose.yml` a la racine : services `mysql` (8.4), `mssql` (SQL Server 2022, `linux/amd64`) et `tests`.
- `tests` est construit par `tests/Dockerfile` (SDK .NET 10 + Node) : build du frontend, tests Vitest, tests .NET unitaires et d'integration.
- Les tests d'integration preparent leurs bases via un compte administrateur de test, creent des comptes en lecture seule et sans droits, et verifient les connecteurs sur moteur reel.
- Commande de reference : `docker compose run --rm tests` (voir `README.md`).
- Hors conteneur, les tests d'integration utilisent les variables `DATADICO_TEST_MYSQL` / `DATADICO_TEST_MSSQL` ; absentes, ils sont signales ignores, jamais reussis silencieusement.
- Sur Apple Silicon, l'image SQL Server s'execute via Rosetta (Colima `--vm-type vz --vz-rosetta` ou Docker Desktop).

## Consequences

Les mots de passe des conteneurs sont des valeurs de test non secretes, definies dans le fichier compose.
