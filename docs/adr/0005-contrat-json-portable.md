# ADR-0005 - Contrat JSON portable et identites

- Statut : Acceptee
- Date : 2026-12-07

## Contexte

Le JSON est le contrat d'echange entre extraction, import hors ligne et partage du dictionnaire. Les identifiants internes SQLite ne sont pas portables.

## Decision

- `formatVersion` semantique (`1.0`) ; une version majeure inconnue est refusee ; une mineure superieure est acceptee si les champs inconnus sont ignorables.
- `kind` : `technical-snapshot` (R1) ou `enriched-dictionary` (R2).
- Identite d'une source : `source.key` (GUID genere a la creation, stable, independant du libelle).
- Identite d'un objet : `(source.key, schema, name)` ; d'une colonne : identite de l'objet + `name`. Comparaison ordinale exacte : les noms sont ceux renvoyes par le moteur (forme canonique) ; aucune normalisation de casse.
- `scope` : `schemas[]` couverts et `complete` (booleen). Seul un instantane `complete=true` peut entrainer des retraits, uniquement dans `scope.schemas`.
- Exclus du contrat : hote, utilisateur, mot de passe, chaine de connexion, donnees metier.
- Limites par defaut (configurables, verifiees aux bornes) : fichier 50 Mo, 50 000 objets, 5 000 colonnes par objet.
- Un JSON Schema est publie dans `docs/contracts/datadico-snapshot-1.0.schema.json`.
- Serialisation `System.Text.Json`, camelCase, enums en chaine.

## Consequences

- Deux sources de catalogues differents peuvent etre associees explicitement (alias de cle) sans fusion par libelle.
- Un renommage d'objet est une suppression + ajout jusqu'a association explicite (R2).
