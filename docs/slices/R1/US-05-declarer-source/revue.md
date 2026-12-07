# Revue lead-dev - US-05 Declarer une source

**Verdict : Approuvee**

## Commandes executees

| Commande | Resultat |
|---|---|
| `dotnet test tests/DataDico.Tests` | Reussi : 110 reussis, 0 echec, 0 ignore (4 s) |
| `dotnet test tests/DataDico.Tests --filter "DeclareSourceTests\|TestConnectionTests\|ExtractSchemaTests\|SourceErrorTests\|OperationRegistryTests\|SecretLeakTests\|ContractSchemaTests\|SecretResolverTests"` | Reussi : 48/48 |
| `npm test` (src/DataDico.Web, vitest) | Reussi : 5 fichiers, 13 tests |
| Integration MySQL + SQL Server (Docker, `tests/DataDico.IntegrationTests`) | Non execute ici ; resultat rapporte par l'orchestrateur |

## Conformite

| Critere | Code | Test | Statut |
|---|---|---|---|
| CA1 creation : identifiant stable, aucun secret stocke ni renvoye | `DeclareSourceEndpoints.cs` (champs interdits l.12, l.102), `SourceResponse` | `DeclareSourceTests.Create_returns_stable_identity_without_secret`, `SecretLeakTests` | OK |
| CA2 modification : identite et objets catalogues conserves | `DeclareSourceEndpoints.Update` l.54-69 | aucun test avec objets + changement de `secretRef` | Non prouve |
| Changement de moteur interdit si objets catalogues | l.62-64 (409 `engine-change-forbidden`) | couvert | OK |
| Validation des champs | `SourceRequestValidator.cs` | `Invalid_fields_return_validation_errors` (displayName, engine seulement) | Partiel |

Securite : aucun mot de passe accepte (champs interdits rejetes), `secretRef` seul persiste, pas de fuite en log (SecretLeakTests).

## Constats bloquants initiaux (corriges)

1. **CA2 non teste** - `tests/DataDico.Tests/Sources/DeclareSourceTests.cs:23-31`
   - Probleme : le seul test de modification garde `secretRef` identique et n'a aucun objet catalogue ; la preservation de `key`/`id` et des objets lors d'un PUT n'est pas prouvee.
   - Impact : regression possible sur l'identite de source (cle de rattachement des imports) sans detection.
   - Correction attendue : test `Update_keeps_identity_and_catalog` : importer un instantane, PUT changeant `displayName` **et** `secretRef`, verifier `id` et `key` inchanges, nombre de `CatalogObjects` inchange, aucun doublon (ou `TestApp.CatalogFingerprint()` egal).
2. **`SourceRequestValidatorTests` absent** (spec-technique, section tests)
   - Probleme : seuls displayName et engine sont testes ; ni bornes de longueur, ni port 0/65536, ni motif de `secretRef`, ni `database` obligatoire pour sqlserver.
   - Impact : les bornes d'entree (exigence securite) ne sont pas verrouillees par les tests.
   - Correction attendue : un `[Theory]` couvrant ces cas (valide/invalide aux limites) sur `SourceRequestValidator.Validate`.

## Constats non bloquants

- `DeclareSourceEndpoints.cs:54-69` : le PUT n'incremente pas `Revision` alors que c'est un jeton de concurrence (`CatalogDbContext.cs:30`) ; un PUT concurrent a un import (qui fait `Revision++`) leve une `DbUpdateConcurrencyException` non traitee -> 500 `unexpected` au lieu de 409. Integrite preservee ; suggere : intercepter et renvoyer 409 `concurrent-modification`.
- l.62 : verification "objets existants" et sauvegarde hors transaction ; le jeton de concurrence couvre le cas.
- Pas de test Vitest pour `SourceForm.vue` / `SourcesView.vue`.
- Ecart accepte : certains noms de tests different de la spec.

## Suivi des constats bloquants

**Verdict limite aux corrections : Approuvee** ; suite Docker reconstruite reussie (voir ci-dessous).

- CA2 : `tests/DataDico.Tests/Sources/DeclareSourceTests.cs:85-106` importe deux objets, change le libelle et `secretRef`, puis verifie identite, objets et unicite.
- Bornes : `DeclareSourceTests.cs:109-170` teste notamment ports, longueurs, motif de `secretRef` et base SQL Server.
- `dotnet test` : 137 tests unitaires reussis ; 22 tests d'integration ignores.
- `docker compose run --rm tests` : succes, 110 tests unitaires et 18 d'integration ; image ancienne, non probante pour les corrections actuelles. `tests/Dockerfile` copie les sources dans l'image et le lancement ne les reconstruit pas.
- Aucun test de mutation execute. Les deux constats concernaient des tests manquants, pas une modification de production.

Constats bloquants restants dans ce perimetre : aucun. Constats non bloquants : aucun nouveau.

## Validation finale R1

`docker compose run --rm --build tests` : 13 tests Vitest, 141 tests .NET unitaires/API et 22 tests d'integration MySQL et SQL Server reussis, aucun echec ni test ignore. Image reconstruite apres les corrections.
