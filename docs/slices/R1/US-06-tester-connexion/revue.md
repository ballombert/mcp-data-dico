# Revue lead-dev - US-06 Tester la connexion

**Verdict : Approuvee** (avec remarques non bloquantes)

## Commandes executees

| Commande | Resultat |
|---|---|
| `dotnet test tests/DataDico.Tests` | Reussi : 110 reussis, 0 echec, 0 ignore (4 s) |
| `dotnet test` filtre (Sources, Extraction, SourceError, OperationRegistry, SecretLeak, ContractSchema, SecretResolver) | Reussi : 48/48 |
| `npm test` (src/DataDico.Web) | Reussi : 5 fichiers, 13 tests |
| Integration MySQL + SQL Server (Docker) | Non execute ici ; resultat rapporte par l'orchestrateur |

## Conformite

| Critere | Code | Test | Statut |
|---|---|---|---|
| CA1 succes : version serveur + lecture metadonnees | `TestConnectionHandler.cs:18-21` | `TestConnectionTests`, integration `TestAsync` par moteur | OK |
| CA2 echec categorise sans fuite de secret | `SourceError.Translate` (`SourceError.cs:67-97`), log l.25 (categorie + code seulement) | `TestConnectionTests`, `SourceErrorTests`, `SecretLeakTests` | OK |
| Lecture seule | `TestConnectionEndpoints.cs:14` (`AsNoTracking`, aucun `SaveChanges`) | pas de test dedie | OK (code) |
| Secrets | `ConnectionSettings.ToString` masque le mot de passe (`ISchemaIntrospector.cs:13`), `PersistSecurityInfo=false`, message pilote jamais renvoye | `SecretLeakTests` (logs + fichiers) | OK |

## Constats bloquants

Aucun.

## Constats non bloquants

- Test `Test_does_not_modify_catalog` (spec) absent ; le code est lecture seule (`TestConnectionEndpoints.cs:14`). Ajouter une assertion `CatalogFingerprint()` serait peu couteux.
- `TestConnectionHandler.cs:20` : `ok:true` et `canListSchemas:true` meme si `visibleSchemaCount == 0` ; un compte sans droits sans erreur fournisseur s'affiche en succes (`ConnectionTestResult.vue:12`). Conforme au contrat de la spec (ambiguite) ; suggere un avertissement ou la categorie `insufficient-permissions`.
- Pas de test d'integration `TestAsync` avec un utilisateur sans droits.
- `SourceErrorTests` ne couvre pas 1042 (MySQL) ni 40/10060/10061/11001/230/262/297/300 (SQL Server).
- Un timeout de connexion MySQL est probablement classe `unreachable` plutot que `timeout`.
- `SourceError.Translate` (`SourceError.cs:67-97`) : tester `ct.IsCancellationRequested` en premier pour tout type d'exception ; aujourd'hui une `InvalidOperationException` sans inner pendant une annulation devient `unexpected`.
- Ecart accepte : certains noms de tests different de la spec.

## Validation finale R1

`docker compose run --rm --build tests` : 13 tests Vitest, 141 tests .NET unitaires/API et 22 tests d'integration MySQL et SQL Server reussis, aucun echec ni test ignore. Image reconstruite apres les corrections.
