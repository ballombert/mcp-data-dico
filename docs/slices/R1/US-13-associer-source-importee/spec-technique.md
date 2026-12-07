# Spec technique - US-13 - Associer explicitement une source importee

| Champ | Valeur |
|---|---|
| Story | [US-13](./us.md) |
| Increment | R1 |
| Statut | Prete |
| ADR | 0005, 0008 |
| Architecture commune | [ARCHITECTURE-R1](../ARCHITECTURE-R1.md) |
| Slice code | `src/DataDico/Features/Import/ResolveSource` |

## Fichiers

- `Features/Import/ResolveSource/SourceResolver.cs` : resolution de la cible d'un document, utilise par `PreviewImport` et `ApplyImport`.
- `Shared/Catalog/SourceAliasEntity.cs`.
- Frontend : `features/import/SourceResolution.vue` (creer / associer a une source du meme moteur).

## Regles

1. `document.source.key` egal a `Source.Key` -> `match: key`.
2. Egal a un `SourceAlias.ExternalKey` -> `match: alias`.
3. Sinon : sans `resolution` -> `status: source-resolution-required`, `candidates` = sources du meme moteur (`id`, `displayName`, `database`). Jamais de rapprochement par libelle.
4. `resolution=create` : nouvelle source avec `key = document.source.key`, libelle/moteur/base du document, aucune configuration de connexion (`connectionStatus: not-configured`).
5. `resolution=associate` + `targetSourceId` : source du meme moteur requise (`400 engine-mismatch`) ; l'application cree l'alias `ExternalKey`.
6. `resolution` fournie alors que la cle est connue : ignoree avec avertissement `resolution-ignored`.

## Tests

| Critere | Test |
|---|---|
| CA1 resolution explicite | `ResolveSourceTests.Unknown_key_requires_resolution_even_with_same_label` ; `Associate_with_other_engine_is_rejected` ; `Associate_creates_alias_used_by_next_import`. |
| CA2 source creee hors ligne | `ResolveSourceTests.Create_from_document_is_browsable_and_not_configured` (puis `GET /api/catalog/search`). |
