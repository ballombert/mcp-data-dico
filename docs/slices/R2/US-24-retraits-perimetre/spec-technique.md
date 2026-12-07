# Spec technique - US-24 - Limiter les retraits au bon perimetre

| Champ | Valeur |
|---|---|
| Story | [US-24](./us.md) |
| Increment | R2 |
| Statut | Prete |
| ADR | 0005, 0006, 0010, 0015 (Proposee) |
| Architecture commune | [ARCHITECTURE-R2](../ARCHITECTURE-R2.md) |
| Slice code | `src/DataDico/Features/Sync/RetiredObjects` |

## Fichiers

- `Shared/Sync/RetirementPolicy.cs` (US-22) : conditions de perimetre et de completude.
- `Features/Sync/RetiredObjects/README.md` : section *Perimetre*.
- Modifie : `Features/Import/PreviewImport` (section `retirement`), `Features/Import/ApplyImport` (aucune logique propre de retrait : uniquement `RetirementPolicy`).
- Frontend : `features/sync/RetirementSummary.vue` (motif de non-retrait).

## Contrats

Section `retirement` de l'apercu :

```json
"retirement": { "applied": false, "reason": "incomplete-snapshot", "absentNotRetired": 7,
                "warnings": ["completeness-not-proven:dd_crm"] }
```

- `reason` : `null` (retraits calcules), `incomplete-snapshot` (`scope.complete = false`), `enriched-dictionary`.
- `absentNotRetired` : objets actifs du perimetre absents du document mais non retires faute de preuve.
- `warnings` : avertissements `scope.warnings` du document + `schema-emptied:<schema>` (schema du perimetre sans objet dans un document complet).

Aucune nouvelle route ; erreurs R1 inchangees (`404 snapshot-not-available` pour une extraction echouee ou annulee).

## Donnees

Aucune migration ; contrat inchange (`scope.schemas`, `scope.complete` ADR-0005).

## Regles

`RetirementPolicy.ShouldRetire(object)` est vrai seulement si toutes les conditions sont reunies :

1. `document.kind = technical-snapshot` ;
2. `document.scope.complete = true` ;
3. `object.SourceId` = source cible resolue ;
4. `object.Schema` appartient a `scope.schemas` (comparaison ordinale) ;
5. `object.Status = active` et objet absent du document ;
6. objet non cite comme source d'un renommage (US-23).

Consequences :

- Les objets d'un schema hors `scope.schemas` ne sont ni retires ni comptes.
- Une extraction echouee, annulee ou expiree ne produit aucun instantane (R1, ADR-0010) : rien n'est importable, donc aucun retrait.
- Une visibilite insuffisante produit `complete = false` (US-07) : aucun retrait, `absentNotRetired` renseigne, avertissement R1 `incomplete-snapshot-no-retirement` conserve.
- Les colonnes absentes d'un objet present dans le document restent retirees (l'objet est entierement decrit par le document).
- `ApplyImport` recalcule la decision sous transaction : aucun retrait n'est decide hors `RetirementPolicy`.

## Frontend

`RetirementSummary.vue` : si `applied = false`, encart *Aucun retrait : instantane incomplet* (ou *dictionnaire enrichi*) avec le nombre d'objets absents non retires et les avertissements ; si `schema-emptied`, alerte explicite avant application.

## Tests

| Critere | Test |
|---|---|
| CA1 instantane complet du premier schema : aucun retrait dans le second | `RetiredObjectsTests.Complete_snapshot_of_one_schema_never_retires_other_schema` (objets dans `dd_sales` et `dd_crm`, instantane complet de `dd_sales` sans `orders` : seul `orders` retire, `dd_crm` intact) ; `RetirementPolicyTests.Other_source_is_untouched`. |
| CA2 echec ou completude non prouvee : aucune absence transformee en retrait | `RetiredObjectsTests.Incomplete_snapshot_retires_nothing_and_reports_absent_count` (`complete=false`, `absentNotRetired`, apres application statuts inchanges) ; `RetiredObjectsTests.Failed_extraction_snapshot_cannot_be_previewed` (operation `failed` -> 404 `snapshot-not-available`, catalogue inchange) ; integration `MySqlIntrospectorTests.Partial_grant_marks_snapshot_incomplete` / SQL Server (R1) enchaine avec un apercu sans retrait. |
| Unitaires | `RetirementPolicyTests` (theorie sur chaque condition 1 a 6) ; `RetirementPolicyTests.Empty_schema_in_complete_snapshot_warns`. |

## Hors perimetre

Completude par schema (un document `complete=false` n'autorise aucun retrait, meme dans un schema prouve) ; retrait manuel.

## Questions ouvertes

- Faut-il autoriser les retraits dans les schemas dont la completude est prouvee lorsque `complete=false` a cause d'un autre schema ? Cela exigerait un champ de completude par schema (contrat 1.2) ; non retenu en R2.
