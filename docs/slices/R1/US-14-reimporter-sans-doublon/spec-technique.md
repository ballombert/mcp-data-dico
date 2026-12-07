# Spec technique - US-14 - Reimporter sans doublon

| Champ | Valeur |
|---|---|
| Story | [US-14](./us.md) |
| Increment | R1 |
| Statut | Prete |
| ADR | 0004, 0005 |
| Architecture commune | [ARCHITECTURE-R1](../ARCHITECTURE-R1.md) |
| Slice code | `src/DataDico/Features/Import/ApplyImport` |

## Conception

Couvert par l'algorithme d'upsert d'US-12 et l'identite ordinale `(SourceId, Schema, Name)` / `(ObjectId, Name)` garantie par des index uniques SQLite.

- Reimport identique : diff vide -> `result: no-changes`, aucune ecriture, revision inchangee.
- Un import ne touche que la source cible et, pour les retraits, les schemas de `scope.schemas`.

## Tests

| Critere | Test |
|---|---|
| CA1 import rejoue | `ReimportTests.Same_snapshot_twice_creates_no_duplicates_and_no_changes` (comptes objets/colonnes, revision, `UpdatedAt`). |
| CA2 homonymes isoles | `ReimportTests.Homonyms_in_other_schema_and_source_are_untouched` (deux sources, deux schemas avec `customer`, reimport d'un seul perimetre). |
