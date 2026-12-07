# Revue lead-dev - US-07 Choisir le perimetre d'extraction

**Verdict : Approuvee**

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
| CA1 liste des schemas visibles + completude ; perimetre inscrit dans l'instantane | `IntrospectorBase.cs`, `MySqlIntrospector.cs:46-95`, `SqlServerIntrospector.cs:34-49`, `ExtractSchemaHandler` | `List_schemas_reports_completeness` (noms seuls) ; aucun test sur `scope.schemas` | Partiel |
| CA2 schema invisible refuse ; completude non prouvee signalee | `IntrospectorBase` etape `checking-scope` (`schema-inaccessible`, avertissement `completeness-not-proven:<schema>`) | integration `Limited_user_cannot_extract_invisible_schema`, `partial_grant`, `Wildcard_grant` (2 moteurs) | OK |
| Injection SQL | `InClause` `@s0..@sn` (`DbReaderExtensions.cs:14-26`), grantee en parametre, `QUOTENAME` cote SQL | - | OK |

## Constats bloquants initiaux (corriges)

1. **CA1 "inscrit dans l'instantane" non teste** - `tests/DataDico.Tests/Extraction/ExtractSchemaTests.cs`
   - Probleme : aucun test ne verifie que `scope.schemas` de l'instantane telecharge egale les schemas demandes.
   - Impact : critere d'acceptation non prouve ; un perimetre mal reporte fausserait l'import (objets hors perimetre / suppressions).
   - Correction attendue : `Snapshot_scope_matches_requested_schemas` : extraire `["dd_sales"]`, telecharger l'instantane, asserter `scope.schemas == ["dd_sales"]` et absence d'objets d'autres schemas.
2. **Completude non verifiee** - `tests/DataDico.Tests/Sources/TestConnectionTests.cs:66-76`
   - Probleme : `List_schemas_reports_completeness` ne verifie que la presence des noms, pas `completenessProven` (le `FakeIntrospector` renvoie `dd_sales=true`, `dd_hr=false`).
   - Impact : le test porte le nom du critere sans le prouver.
   - Correction attendue : deserialiser la reponse et asserter `dd_sales.completenessProven == true` et `dd_hr.completenessProven == false`.

## Constats non bloquants

- `MySqlIntrospector.cs:46-72` : la preuve de completude ignore les revocations partielles (`partial_revokes=ON` : SELECT global + `REVOKE SELECT ON db.*` peut etre considere prouve, faux positif). A verifier / documenter.
- Privileges obtenus via roles non pris en compte : erreur du cote sur (non prouve).
- Correspondance des schemas visibles en `Ordinal` (`IntrospectorBase.cs:37`) : sensible a la casse (peut surprendre sur MySQL insensible a la casse).
- Pas de test Vitest pour `ScopePicker.vue`.
- Ecart accepte : certains noms de tests different de la spec.

## Suivi des constats bloquants

**Verdict limite aux corrections : Approuvee** ; suite Docker reconstruite reussie (voir ci-dessous).

- `tests/DataDico.Tests/Extraction/ExtractSchemaTests.cs:25-42` verifie le perimetre telecharge et le schema de tous les objets.
- `tests/DataDico.Tests/Sources/TestConnectionTests.cs:67-76` verifie les deux valeurs de `completenessProven`.
- `dotnet test` : 137 tests unitaires reussis ; 22 tests d'integration ignores.
- `docker compose run --rm tests` : succes, 110 tests unitaires et 18 d'integration ; image ancienne, non probante pour les corrections actuelles. Les sources sont copiees dans l'image par `tests/Dockerfile`.
- Aucun test de mutation execute. Les deux constats concernaient des tests manquants, pas une modification de production.

Constats bloquants restants dans ce perimetre : aucun.

Non bloquant : le faux introspecteur construit seulement des objets des schemas demandes (`tests/DataDico.Tests/Infrastructure/FakeIntrospector.cs:18-23`) ; le test ne simule pas de retour hors perimetre.

## Validation finale R1

`docker compose run --rm --build tests` : 13 tests Vitest, 141 tests .NET unitaires/API et 22 tests d'integration MySQL et SQL Server reussis, aucun echec ni test ignore. Image reconstruite apres les corrections.
