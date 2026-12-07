# Revue lead dev - US-11 - Previsualiser un import hors ligne

| Champ | Valeur |
|---|---|
| Story | [US-11](./us.md) |
| Spec | [spec-technique.md](./spec-technique.md) |
| Date | 2026-12-07 |
| Verdict | **Approuvee** |

## Perimetre revu

- `src/DataDico/Features/Import/PreviewImport/` (`PreviewImportEndpoints.cs`, `PreviewImportHandler.cs`), `Features/Import/ImportDiff.cs`, `Features/Import/PreviewStore.cs`.
- `Shared/Contract/` (`SnapshotValidator.cs`, `SnapshotJson.cs`, `SnapshotNormalizer.cs`, `SnapshotLimits.cs`, `SnapshotDocument.cs`), `docs/contracts/datadico-snapshot-1.0.schema.json`, `Features/Hosting/Startup/AppHost.cs` (limites Kestrel).
- Frontend : `src/DataDico.Web/src/features/import/ImportView.vue`, `DiffTable.vue`, `importApi.ts`.
- Tests : `tests/DataDico.Tests/Import/ImportTests.cs` (`PreviewImportTests`, `ApplyImportTests.Incomplete_snapshot_never_retires`, `Objects_outside_scope_are_untouched`), `Contract/ContractSchemaTests.cs` (`SnapshotValidatorTests`).

## Commandes executees

| Commande | Resultat |
|---|---|
| `dotnet test tests/DataDico.Tests` | Reussi : 110 reussis, 0 echec, 0 ignore. Les tests d'integration (MySQL / SQL Server) sont dans `tests/DataDico.IntegrationTests`, non executes ici. |
| `dotnet test tests/DataDico.Tests --no-build --filter "FullyQualifiedName~DataDico.Tests.Import\|FullyQualifiedName~DataDico.Tests.Catalog\|FullyQualifiedName~SnapshotValidatorTests"` | Reussi : 41 reussis, 0 echec. |
| `npm test` (`src/DataDico.Web`) | Reussi : 5 fichiers, 13 tests (aucun test pour `features/import`). |
| Verification manuelle : binaire `datadico serve --port 18765` sur un repertoire de donnees jetable, requetes `curl` | Voir constats (document `"objects":[null]` -> 500 ; fichier de 53 Mo -> 413 `invalid-request` ; `Content-Type: text/plain` -> 500). |
| `docker compose run --rm tests` | Non execute dans cette revue (execution Docker en cours ailleurs) ; resultat rapporte par l'orchestrateur. |

## Conformite

| Element | Constat |
|---|---|
| CA1 apercu hors ligne, sans ecriture | `PreviewImportHandler` ne depend d'aucun introspecteur ; lectures `AsNoTracking`, seule ecriture = `PreviewStore` en memoire (`PreviewImportHandler.cs:53`). Teste par `Preview_does_not_write_catalog` (empreinte SQLite identique) et `ResolveSourceTests.Create_from_document_is_browsable_and_not_configured` (`Introspector.Calls == 0`). |
| CA2 document invalide bloque | Codes `invalid-json`, `unsupported-format-version`, `unsupported-kind`, `missing-field`, `invalid-value`, `duplicate-object`, `duplicate-column`, `unknown-column-reference`, `fk-column-count-mismatch`, `dangling-reference`, `object-outside-scope`, `too-many-objects`, `too-many-columns` implementes ; erreurs agregees avec `path`. 413 `file-too-large` sous 50 Mo + 1 Mo. `404 snapshot-not-available`, `400 engine-mismatch` presents. Sauf constat bloquant B1. |
| Diff | Identite ordinale `(schema, name)` ; `modified` avec details (kind, commentaire, colonnes, PK, UK, FK, index) ; `retired` seulement si `complete=true` et dans `scope.schemas` ; avertissement `incomplete-snapshot-no-retirement` ; liste bornee a 500 avec `truncated`. Conforme. |
| PreviewStore | Max 20, TTL 30 min, verrou, consommation unique. Conforme. |
| ADR-0005 | Version majeure inconnue refusee, mineure acceptee (`Minor_version_is_accepted_but_major_is_not`). Comparaison ordinale sans normalisation de casse, coherente avec l'index unique SQLite (collation BINARY). |

## Constats bloquants initiaux (corriges)

### B1 - Element `null` dans un tableau du document -> 500 au lieu de `400 invalid-document`

- **Fichier** : `src/DataDico/Shared/Contract/SnapshotValidator.cs:56-58` (`o.Schema` sur un objet null), `:75-77` (`fk.ReferencedSchema`), `:102-104` (`col.Name`), `:126-128` (`uk.Columns`, `fk.Columns`), `:141-143` (`ic.Name`).
- **Probleme** : `System.Text.Json` accepte `"objects": [null]`, `"columns": [null]`, `"foreignKeys": [null]`, `"uniqueConstraints": [null]`, `"indexes": [{"columns": [null]}]`. Le validateur dereference ces elements sans test : `NullReferenceException`. Verifie : `POST /api/imports/preview` avec `"objects":[null]` renvoie `500 unexpected`. Le schema publie (`docs/contracts/datadico-snapshot-1.0.schema.json`, `objects.items = $ref object`) interdit ces valeurs.
- **Impact** : CA2 non respecte (« import bloque avec motif ») : l'utilisateur recoit une erreur inattendue sans chemin ni code ; un journal d'erreur est produit pour une simple entree invalide.
- **Correction attendue** : dans `SnapshotValidator`, signaler chaque element null de `objects`, `columns`, `uniqueConstraints`, `foreignKeys`, `indexes`, `indexes[].columns` par `invalid-value` (chemin `objects[i]`, `objects[i].columns[c]`, etc.) et l'ignorer pour la suite de la validation ; ajouter les cas dans `SnapshotValidatorTests` et un cas HTTP 400 dans `PreviewImportTests`.

## Constats non bloquants

1. **Fichier > 51 Mo : code d'erreur generique** - `AppHost.cs:44` fixe `MaxRequestBodySize` a 50 Mo + 1 Mo ; au-dela, Kestrel leve `BadHttpRequestException` avant le controle `PreviewImportEndpoints.cs:26` : reponse `413` mais `code: invalid-request` (verifie avec 53 Mo) au lieu de `file-too-large`. Suggestion : mapper le 413 de `ProblemExceptionHandler` vers `file-too-large` pour `/api/imports/preview`.
2. **Corps non JSON et non multipart -> 500** - `PreviewImportEndpoints.cs:37` : `ReadFromJsonAsync` leve `InvalidOperationException` (type de contenu non JSON), seule `JsonException` est capturee (`:39`). Verifie : `Content-Type: text/plain` -> 500. Attendu : `400 validation-failed`.
3. **References FK incoherentes partiellement controlees** - `referencedColumns` n'est pas verifie contre les colonnes de l'objet reference present dans le document (seul le nombre est compare, `SnapshotValidator.cs:134`).
4. **Memoire** - jusqu'a 20 documents de 50 Mo gardes en memoire (`PreviewStore`) ; acceptable en R1 mono-utilisateur, a surveiller.
5. **Tests** - noms differents de la spec (ecart accepte) : `ImportDiffTests` absent (diff couvert par les tests HTTP `ApplyImportTests`), `Unknown_major_version_returns_400` couvert par `Invalid_document_reports_all_issues_with_paths`, pas de « theorie par code d'erreur » (`unsupported-kind`, `invalid-json` via fichier couverts partiellement). Aucun test Vitest pour `ImportView.vue` / `DiffTable.vue`.

## Suivi du constat bloquant

**Verdict limite a la correction : Approuvee** ; suite Docker reconstruite reussie (voir ci-dessous).

- `src/DataDico/Shared/Contract/SnapshotValidator.cs:53-56,156-187` detecte les elements null avant dereferencement et retourne leurs chemins.
- `tests/DataDico.Tests/Import/ImportTests.cs:98-124` verifie par HTTP les tableaux cites, avec 400, `invalid-document`, chemin et `invalid-value`. Sans la detection, les cas dereferences ne satisfont pas ces assertions ; mutation non executee.
- `dotnet test` : 137 tests unitaires reussis ; 22 tests d'integration ignores.
- `docker compose run --rm tests` : succes, 110 tests unitaires et 18 d'integration ; image ancienne, non probante pour les corrections actuelles. Les sources sont copiees dans l'image par `tests/Dockerfile`.

Constats bloquants restants dans ce perimetre : aucun. Constats non bloquants : aucun nouveau.

## Validation finale R1

`docker compose run --rm --build tests` : 13 tests Vitest, 141 tests .NET unitaires/API et 22 tests d'integration MySQL et SQL Server reussis, aucun echec ni test ignore. Image reconstruite apres les corrections.
