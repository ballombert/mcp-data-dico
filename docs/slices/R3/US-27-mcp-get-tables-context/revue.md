# Revue lead dev - US-27

## Verdict final (troisieme decision)

**Approuvee.**

Le reliquat bloquant de la seconde passe est corrige. Aucun identifiant n'est coupe par prefixe : lors d'une enveloppe trop grande, les diagnostics utilisent explicitement une reference `@<index>` avec `identifierEncoding: "request-index"` et `requestIndex`, resolue depuis la demande dedoublonnee. `truncated` devient vrai, et les champs du DTO restent absents lorsque ce mode n'est pas utilise.

## Commandes executees (troisieme passe)

- `dotnet test /Users/bea/Sources/mcp-data-dico/DataDico.slnx --no-restore` : succes. `DataDico.Tests` : **419/419** ; `DataDico.IntegrationTests` : **0 execute, 22 ignores** faute de configuration des bases dans cette commande.
- `docker compose run --rm tests` : succes. `DataDico.IntegrationTests` : **22/22** ; `DataDico.Tests` : **389/389**.
- Verification locale des liens Markdown des README de la story et de la slice : succes, aucun lien local manquant.
- Mutation temporaire hors depot : remplacement des references ordinales du compacteur par des prefixes tronques. Les tests `ContextSizeBudgetTests` echouent alors (**2 echecs, 3 reussites**) sur `Minimum_budget_always_bounds_a_maximum_diagnostics_envelope` et `Maximum_not_returned_identifiers_are_correlated_without_partial_names`. Cette mutation confirme que les tests de regression detectent le reliquat sans modifier le code de production.
- Recherche ciblee dans la slice : aucune requete SQL brute, aucun `Substring` ni autre decoupe d'identifiant dans `ContextSizeBudget`.

## Constats bloquants

Aucun.

## Anomalies precedentes reverifiees

- `ContextSizeBudget.cs` : suppression totale de la troncature de `UnavailableTableContext.Requested` et `NotReturnedTableContext.QualifiedName`. Le mode compact emet uniquement `@<index>` accompagne de ses metadonnees explicites.
- `GetTablesContextHandler.cs:109-116` : la liste `requested` apres dedoublonnage est fournie au budget, ce qui rend l'index stable et correlable a `tables`.
- `GetTablesContextResult.cs:86-101` : l'ajout est limite aux deux champs optionnels de diagnostic, avec omission JSON lorsqu'ils sont `null` ; la forme existante est donc inchangee hors compaction.
- `ContextSizeBudgetTests.cs:49-180` : couverture de l'enveloppe minimale a dix noms maximaux, conservation integrale quand l'espace suffit, correlation de `unavailable` et `notReturned`, indicateur `truncated` et borne UTF-8 finale.
- `spec-technique.md:119-121,141` : le comportement de compaction et ses champs sont documentes dans le contrat ; il s'agit du mode compact contractuel exige par le constat de la seconde passe, sans changement des autres DTO ni des limites.
- La resolution des objets reste bornee aux couples demandes, les tests de chaine US-26/US-27 sont presents, et les branches `indexes`, FK entrantes, limites et raisons de FK restent couvertes.

## Constats non bloquants

Aucun.

## Conformite generale verifiee

- **Conformite US/specification** : CA1 et CA2 couverts, limites explicites, chaque demande representee une seule fois ; les indisponibilites et les limites ne sont ni inventees ni masquees.
- **ADR/VSA** : code propre a la slice ; `Shared/Catalog/IncomingForeignKeys.cs` reste justifie par son usage dans deux slices. Aucun appel de handler a handler.
- **ADR-0005 / contrat JSON** : identites portables en camelCase, absence d'`Id` SQLite, mode `request-index` explicite et omissible ; aucune modification non liee au correctif.
- **ADR-0008 / ADR-0009** : aucun secret, identifiant de connexion ou detail d'endpoint local dans la reponse ; surface MCP inchangée.
- **ADR-0010 / operations** : aucune interaction avec les operations longues ou l'import ; transaction de lecture unique et propagation de l'annulation conservees.
- **Correction** : concurrence catalogue geree par la transaction existante, aucune injection SQL possible dans la resolution (expressions EF parametrees), bornes re-mesurees apres ajout de `notReturned`.
- **Documentation** : README de story et README de slice presents, liens valides. Le statut du README reste **`En revue`** ; il n'a pas ete modifie.
