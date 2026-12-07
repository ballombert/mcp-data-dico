# ADR-0015 - Annotations versionnees, dictionnaire enrichi et plan d'import partage

- Statut : Proposee
- Date : 2026-12-07

## Contexte

R2 ajoute l'enrichissement humain (descriptions, domaines, enumerations, indicateurs, relations metier), l'export/import du dictionnaire enrichi, la resolution des conflits, les retraits/reactivations et les renommages explicites. ADR-0004 et ADR-0005 annoncent ces capacites sans fixer leur mecanique. Plusieurs slices (Import, Sync, Catalog, Relations) doivent partager la meme logique de calcul et de verification, sans qu'une slice appelle le handler d'une autre (ADR-0003).

Cet ADR complete ADR-0004, ADR-0005 et ADR-0010 ; il ne les contredit pas.

## Decision

1. **Stockage des annotations** : colonnes dediees sur `Sources`, `CatalogObjects`, `CatalogColumns`, distinctes de `NativeComment`. L'etat de description est explicite (`DescriptionStatus` : `undocumented`, `documented`, `cleared`) pour distinguer absence et effacement volontaire.
2. **Concurrence par entite** : `AnnotationVersion` (entier, jeton de concurrence EF Core) sur chaque entite annotable, `Version` sur chaque relation metier. Ecriture via `If-Match: "<version>"` obligatoire (`428 if-match-required`) ; version differente -> `409 annotation-conflict` avec l'etat courant. Les ecritures techniques (import d'instantane) ne modifient jamais ces jetons. `Source.Revision` reste le jeton des imports.
3. **Relations metier** : tables `BusinessRelations` + `BusinessRelationColumns` (paires ordonnees), identite portable `Key` (GUID), statut `valid` / `orphaned` recalcule par un service partage a chaque ecriture qui touche objets ou colonnes concernes.
4. **Contrat 1.1** : `kind = enriched-dictionary`, version mineure `1.1` compatible ascendante (un instantane `1.0` reste valide). Un dictionnaire enrichi :
   - ne provoque jamais de retrait ni de reactivation ;
   - ne modifie jamais la partie technique d'un objet deja present (il ne cree que les objets absents) ;
   - fusionne annotations et relations : local conserve par defaut, remplacement seulement par choix explicite par element.
5. **Plan d'import partage** : le calcul (diff technique, fusion des annotations et relations, politique de retrait, renommages) est deplace dans `Shared/Sync/` avec le `PreviewStore`. L'apercu devient mutable par des endpoints dedies (resolutions, renommages) et porte un `previewVersion`. L'application recalcule le plan dans la transaction et compare son empreinte (incluant les versions d'annotation lues) ; toute difference -> `409 preview-stale`.
6. **Renommage** : uniquement par association explicite dans un apercu d'instantane technique ; la ligne de l'ancien objet est conservee (meme `Id`) et prend la nouvelle identite, ce qui rattache annotations et relations sans doublon. Aucune heuristique de rapprochement.

## Consequences

- Les slices Import/Sync deviennent des facades fines (endpoints + vues) autour de `Shared/Sync`.
- `ImportDiff.cs` et `PreviewStore.cs` (R1, `Features/Import/`) sont deplaces dans `Shared/Sync/` sans changement de comportement R1.
- `409` est utilise plutot que `412` pour rester homogene avec les conflits R1 (`preview-stale`) et le client HTTP unique (ADR-0012).
- Les outils MCP (R3) s'appuieront sur `Status`, `IsIgnored` et le statut des relations sans logique supplementaire.

## Alternatives ecartees

- Table d'annotations generique (cible polymorphe) : requetes de recherche et contraintes plus complexes, sans gain.
- Verrou pessimiste a l'edition : inadapte a plusieurs onglets/processus et a SQLite.
- Detection automatique de renommage par similarite : contraire a EF-09.
