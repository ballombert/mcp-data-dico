# Spec technique - US-35 - Proteger la configuration et les contenus

| Champ | Valeur |
|---|---|
| Story | [US-35](./us.md) |
| Increment | R1 |
| Statut | Prete |
| ADR | 0008, 0009 |
| Architecture commune | [ARCHITECTURE-R1](../ARCHITECTURE-R1.md) |
| Slice code | `src/DataDico/Shared/Security` |

## Fichiers

- `Shared/Security/LocalRequestGuard.cs` (ADR-0009), `CorrelationMiddleware.cs`, `README.md` (slice transverse).
- `Shared/Secrets/SecretResolver.cs` (ADR-0008).
- `Shared/Introspection/SourceError.cs` : messages fixes par categorie.

## Regles

- `SecretResolver.Resolve(ref)` : env `DATADICO_SECRET_<REF>` puis `secrets.json` (droits 600 exiges sous Unix, sinon ignore + journal d'avertissement sans contenu). Le secret n'est jamais place dans un objet serialisable, un journal ou une exception.
- Les chaines de connexion sont construites en memoire uniquement (`MySqlConnectionStringBuilder`, `SqlConnectionStringBuilder`) ; `PersistSecurityInfo=false`.
- Gestion globale des exceptions : reponse `500 unexpected` sans message d'exception ; journal avec type d'exception et `correlationId`, sans message des exceptions de pilote.
- Les colonnes sensibles et enumerations relevent de R2 ; en R1, aucune valeur metier n'est lue (requetes catalogue uniquement, US-08).
- MCP (R3) reutilisera les memes objets de reponse sans champ de connexion.

## Tests

| Critere | Test |
|---|---|
| CA1 secret absent partout | `SecretLeakTests.Secret_never_appears_in_catalog_export_errors_or_logs` : secret sentinelle via variable d'environnement, extraction (factice) + export + test de connexion en echec + journaux captures ; recherche de la sentinelle dans `catalog.db`, fichiers d'instantane, reponses et journaux. `SecretResolverTests` (ordre de priorite, droits 600). |
| CA2 aucune valeur metier | `MySqlExtractionTests.Extraction_uses_only_catalog_queries` / SQL Server (compte sans droit de lecture des tables). |
| Garde locale | `LocalRequestGuardTests` (remote IP, Host, Origin, en-tete CSRF). |
