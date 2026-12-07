# Revue lead dev - US-35 - Proteger la configuration et les contenus

| Champ | Valeur |
|---|---|
| Story | [US-35](./us.md) |
| Spec | [spec-technique.md](./spec-technique.md) |
| Date | 2026-12-07 |
| Verdict | **Approuvee** |

## Perimetre revu

- `Shared/Security/LocalRequestGuard.cs`, `Shared/Security/README.md`, `Shared/Http/Problems.cs` (`CorrelationMiddleware`, `ProblemExceptionHandler`).
- `Shared/Secrets/SecretResolver.cs`, `Shared/Secrets/README.md`, `Shared/Introspection/ConnectionSettingsFactory.cs`, `SourceError.cs`, `ISchemaIntrospector.cs`, construction des chaines dans `MySql/MySqlIntrospector.cs` et `SqlServer/SqlServerIntrospector.cs`.
- Tests : `Security/LocalRequestGuardTests.cs`, `Security/SecretLeakTests.cs`, `Shared/SharedUnitTests.cs` (`SecretResolverTests`, `SourceErrorTests`), `Import/ApplyImportAtomicityTests.cs` (500 avec `correlationId`).

## Commandes executees

| Commande | Resultat |
|---|---|
| `dotnet test tests/DataDico.Tests --filter "Category!=Integration"` | Reussi : 110 reussis, 0 echec, 0 ignore (filtre sans effet, integration dans un projet separe). |
| `npm test` (`src/DataDico.Web`) | Reussi : 5 fichiers, 13 tests. |
| `docker compose run --rm --build tests` (MySQL + SQL Server, dont CA2 `Extraction_uses_only_catalog_queries`) | Non execute ici ; resultat rapporte par l'orchestrateur. |

## Conformite

| Element | Constat |
|---|---|
| CA1 secret absent partout | `SecretResolver` : variable `DATADICO_SECRET_<REF>` puis `secrets.json` ; magasin lisible/ecrivable par groupe/autres refuse (`SecretResolver.cs:35-40`) avec avertissement sans contenu (`ConnectionSettingsFactory.cs:14-15`) ; reference validee par regex (pas de traversee). Chaines construites en memoire avec `PersistSecurityInfo=false` (`MySqlIntrospector.cs:21`, `SqlServerIntrospector.cs:21`). Messages d'erreur fixes, message du pilote jamais conserve (`SourceError.cs:67-98`). 500 `unexpected` sans message, journal type + `correlationId` (`Problems.cs:61-62`). `SecretLeakTests` : sentinelle absente des reponses (creation, test, schemas, extraction, export, echec d'authentification avec mot de passe dans l'exception interne), des journaux (niveau Debug, exceptions incluses) et de tous les fichiers du repertoire de donnees (dont `-wal` et instantanes). |
| CA2 aucune valeur metier | Requetes `information_schema` / `sys.*` parametrees (`InClause`) ; preuve en integration (compte sans droit de lecture) rapportee par l'orchestrateur. Colonnes sensibles/enumerations hors R1 (R2). |
| Garde locale | Voir revue US-02 : 4 cas testes. |
| ADR | 0008 et 0009 respectes ; `Shared/` justifie (transverse). |

## Constats bloquants

Aucun.

## Constats non bloquants

1. **Ecart accepte** : un depassement de taille Kestrel (413) renvoie le code `invalid-request` (`Problems.cs:56-58`) ; noms de tests differents de la spec (`Secret_never_leaks_through_api_logs_or_files`).
2. `SecretLeakTests` remplace `SecretResolver` par `FakeSecrets` (`TestApp.cs:56-58`, `:142-148`) alors que la spec prevoit une sentinelle via variable d'environnement : le chemin reel `SecretResolver` -> `ConnectionSettingsFactory` n'est couvert que par les tests unitaires de `SecretResolverTests`. Le chemin 500 `unexpected` n'est pas inclus dans la recherche de sentinelle.
3. `ConnectionSettings` (`ISchemaIntrospector.cs:6-14`) est un `record` public portant `Password` : serialisable par `System.Text.Json` si un jour renvoye ou journalise en structure. `ToString` est surcharge (sans secret) ; ajouter `[JsonIgnore]` sur `Password` fermerait le risque conformement a la regle "jamais dans un objet serialisable".
4. `SecretResolver.cs:41-52` : seules les `JsonException` sont interceptees ; une erreur d'acces au fichier (`UnauthorizedAccessException`, `IOException`) remonte en `500 unexpected` au lieu de `secret-missing`/magasin invalide (aucune fuite, diagnostic moins precis).
5. `SecretResolver.EnvironmentVariableName` (`SecretResolver.cs:24-25`) : `crm-prod`, `crm.prod` et `crm_prod` partagent la meme variable `DATADICO_SECRET_CRM_PROD` ; a documenter.

## Validation finale R1

`docker compose run --rm --build tests` : 13 tests Vitest, 141 tests .NET unitaires/API et 22 tests d'integration MySQL et SQL Server reussis, aucun echec ni test ignore. Image reconstruite apres les corrections.
