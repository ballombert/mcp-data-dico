# Spec technique - US-17 - Decrire les valeurs et indicateurs

| Champ | Valeur |
|---|---|
| Story | [US-17](./us.md) |
| Increment | R2 |
| Statut | Prete |
| ADR | 0003, 0004, 0007, 0015 (Proposee) |
| Architecture commune | [ARCHITECTURE-R2](../ARCHITECTURE-R2.md) |
| Slice code | `src/DataDico/Features/Catalog/Annotate` |

## Fichiers

- Etend la slice d'US-16 : `AnnotationRequests.cs` (`ColumnAnnotationRequest`), `AnnotationValidator.cs` (enumerations), `AnnotateHandler.cs`.
- `Shared/Catalog/Annotations/EnumValue.cs` (`record EnumValue(string Value, string Label)`) ; `CatalogColumn.EnumValues` mappe en `ToJson` (`EnumValuesJson`).
- Modifie : `Features/Catalog/BrowseCatalog/GetObjectHandler.cs` (expose `isSensitive`, `enumValues`, `isIgnored`).

## Contrats

`PUT /api/catalog/columns/{id}/annotation` (If-Match requis) :

```json
{ "descriptionStatus": "documented", "description": "Etat de la commande",
  "isSensitive": true,
  "enumValues": [ { "value": "P", "label": "En preparation" }, { "value": "E", "label": "Expediee" } ] }
```

- `isSensitive` bool requis ; `enumValues` liste requise (vide autorisee), ordre conserve, 0..500 elements ; `value` 1..200 (non `Trim`, comparaison ordinale, unique) ; `label` 1..500 apres `Trim`.
- Erreurs `validation-failed`, `errors[].path` indexe : `enumValues[3].value` / `duplicate-enum-value`, `enum-value-empty`, `enum-value-too-long`, `enum-label-required`, `enum-label-too-long`, `too-many-enum-values`.
- `PUT /api/catalog/objects/{id}/annotation` : `isIgnored` bool requis (US-16).
- Reponses, ETag, 404, 428, 409 `annotation-conflict` : identiques a US-16.

`GET /api/catalog/objects/{id}` : chaque colonne porte `annotation.isSensitive`, `annotation.enumValues` ; l'objet porte `annotation.isIgnored`. `GET /api/catalog/search` : `filter=all` inclut les objets ignores (avec `isIgnored: true`), `filter=ignored` les isole.

## Donnees

`CatalogColumns.IsSensitive`, `CatalogColumns.EnumValuesJson`, `CatalogObjects.IsIgnored` (migration `R2Annotations`). Export : US-19.

## Regles

- Les enumerations sont saisies uniquement : aucun appel a `ISchemaIntrospector` ni `SecretResolver` dans la slice (dependances non injectees dans `AnnotateHandler`).
- `isSensitive` est un indicateur documentaire ; il ne masque rien dans l'administration (aucune donnee n'est lue).
- `isIgnored` : l'objet reste visible, recherchable et editable dans l'API d'administration et la Vue. La regle d'exclusion MCP (`IsIgnored = false AND Status = active`) sera appliquee par les outils R3 (US-26, US-27) ; aucun outil MCP n'est expose en R2 (ADR-0007).
- Annotation d'une colonne d'un objet ignore ou retire : autorisee.

## Frontend

- `features/catalog/ColumnAnnotationDialog.vue` : description, case *Sensible*, `EnumValuesEditor.vue` (ajout/suppression/reordonnancement de couples, doublon signale avant envoi, compteur 500), rappel fixe *Ne saisissez ni donnees personnelles ni secrets dans les valeurs et libelles.*
- `AnnotationEditor.vue` (objet) : case *Ignorer cet objet* avec aide *Exclu des outils MCP a partir de R3*.
- `ObjectView.vue` : badges *Sensible*, *Enumeration (n)*, *Ignore*.

## Securite

EF-14 : rappel de saisie ; aucune valeur metier lue ; contenu des enumerations non journalise.

## Tests

| Critere | Test |
|---|---|
| CA1 couples valeur/libelle et sensibilite persistes sans lecture des valeurs sources | `AnnotateTests.Column_enum_values_and_sensitive_flag_persist_in_order` (PUT puis GET objet apres nouvel hote sur le meme repertoire) ; `AnnotateTests.Column_annotation_never_calls_introspector` (factory avec `ThrowingIntrospector`, source non configuree). |
| CA2 objet ignore reste editable en administration | `AnnotateTests.Ignored_object_remains_searchable_readable_and_editable` (`filter=all` et `filter=ignored`, GET objet, PUT description apres `isIgnored=true`). Exclusion MCP : testee en R3 par `SearchTablesToolTests.Ignored_and_retired_objects_are_excluded` (US-26) et `GetTablesContextToolTests.Ignored_object_is_unavailable` (US-27). |
| Bornes | `AnnotationValidatorTests.Enum_values` (theorie : 500/501 elements, valeur 200/201, doublon ordinal `a`/`A` accepte, doublon exact refuse avec chemin indexe, libelle vide). |

## Hors perimetre

Exclusion MCP effective (R3) ; deduction automatique des enumerations ; politique de masquage ; enumerations au niveau objet.
