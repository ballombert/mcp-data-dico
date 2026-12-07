# Revue lead-dev - US-08 Extraire les metadonnees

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
| CA1 extraction en arriere-plan, 202 + `Location`, etapes de progression, instantane valide | `ExtractSchemaEndpoints.cs`, `ExtractSchemaHandler.cs`, `SnapshotValidator` | `Extraction_runs_in_background_and_produces_valid_snapshot` | OK |
| Requetes catalogue uniquement (`information_schema` / `sys`), une connexion | `MySqlIntrospector`, `SqlServerIntrospector`, `IntrospectorBase.Guard` | integration : `general_log` (MySQL), utilisateur VIEW DEFINITION seul (SQL Server) | OK |
| CA2 noms quotes, homonymes, ordre des FK composites | FK ordonnees par `ORDINAL_POSITION` / `constraint_column_id` ; assembleur cle `(schema, name)` ordinal | homonymes partiels (`dd_hr.customer` / `dd_sales.customer`) ; rien pour noms quotes ni FK composites | Non prouve |
| Injection SQL | parametres `@s0..@sn` uniquement | - | OK |

## Constats bloquants initiaux (corriges)

1. **CA2 non teste pour noms quotes et FK composites** - `tests/DataDico.IntegrationTests/Fixtures/MySqlFixture.cs:26-68`, `Fixtures/SqlServerFixture.cs:41-79`
   - Probleme : les fixtures ne contiennent ni FK composite ni nom necessitant quotage (espace, mot reserve, casse mixte) ; tests spec `Preserves_quoted_names_and_homonyms` et `Preserves_composite_fk_order` absents pour chaque moteur.
   - Impact : critere d'acceptation non prouve sur moteur reel ; une regression d'ordre de colonnes FK produirait un dictionnaire faux.
   - Correction attendue : ajouter aux deux fixtures une table au nom quote (ex. `` `Order Line` `` / `[Order Line]`, colonne `select`) et une FK composite dont l'ordre differe de l'ordre des colonnes ; tests asserting noms exacts et ordre `columns`/`referencedColumns`.
2. **`SnapshotAssemblerTests` absents** (spec-technique, tests unitaires)
   - Probleme : aucun test unitaire sur l'assemblage (tri, contraintes composites, colonnes incluses d'index).
   - Impact : la logique d'assemblage n'est couverte que par l'integration Docker.
   - Correction attendue : tests unitaires de l'assembleur avec lignes brutes desordonnees -> objets tries, FK composite dans l'ordre, colonnes `included` d'index preservees.

## Constats non bloquants

- Pas de test au-dela de 200 schemas (borne du perimetre).
- Longueur des noms de schemas demandes non bornee a l'entree (le validateur d'instantane borne en sortie).
- Nombre d'extractions concurrentes non borne.
- Ecart accepte : secret absent a l'extraction -> 409 `secret-missing`.
- `generator.name` vaut `datadico` alors que l'exemple d'ARCHITECTURE-R1 indique `DataDico` : aligner la doc ou le code.
- Ecart accepte : certains noms de tests different de la spec.

## Suivi des corrections par le lead dev

Verdict : **Approuvee**. Les fixtures et tests MySQL et SQL Server verifient les noms quotes, les homonymes et l'ordre des colonnes de FK composites. Les tests de `SnapshotAssembler` verifient les tris et les colonnes d'index incluses. Aucun constat bloquant restant.

## Validation finale R1

`docker compose run --rm --build tests` : 13 tests Vitest, 141 tests .NET unitaires/API et 22 tests d'integration MySQL et SQL Server reussis, aucun echec ni test ignore. Image reconstruite apres les corrections.
