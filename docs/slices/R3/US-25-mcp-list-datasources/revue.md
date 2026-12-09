# Revue lead dev - US-25 (boucle 3)

**Verdict : Approuvee**

Toutes les anomalies relevees lors des boucles precedentes sont corrigees et couvertes par des tests. Aucun constat bloquant, non bloquant, ni question d'ADR ouverte ne subsiste.

## Commandes executees et resultats reels

- `dotnet test DataDico.slnx --no-restore` : code de sortie 0 ; 335/335 tests `DataDico.Tests` reussis, 22 tests d'integration ignores hors Docker faute de variables de bases.
- `docker compose run --rm tests` : code de sortie 0 ; 22/22 tests d'integration reussis et 335/335 tests unitaires/processus reussis.
- Test mutationnel en copie temporaire : retrait de `ApplyToolSchemas` de `McpServerSetup`, puis execution de `ListDatasourcesTests.Tool_is_annotated_read_only`. Le test a echoue comme attendu car la description publiee ne contenait plus les limites, la copie a ensuite ete supprimee.
- Validation programmatique des liens Markdown locaux des deux README US-25, de `us.md` et de `spec-technique.md` : 11 liens verifies, 0 lien casse.

## Constats bloquants

Aucun.

## Constats non bloquants

Aucun.

## Revalidation des anomalies precedentes

- `ListDatasourcesTool.ApplyInputSchemaLimits` et le filtre sortant de `McpServerSetup` publient maintenant `minimum`, `maximum`, `default` et la description a partir de `McpLimitsOptions`. `Tool_is_annotated_read_only` et `Tool_schema_and_behavior_track_configured_limits` valident le schema reel renvoye par `tools/list`.
- `ListDatasourcesHandler` utilise une collation SQLite `DATADICO_ORDINAL` branchee sur `StringComparer.Ordinal` pour le `ORDER BY` et le predicat keyset. `Pages_sources_with_net_ordinal_order` couvre les ordres divergeant entre SQLite BINARY et .NET pour U+E000/U+10000, y compris l'egalite de `DisplayName`.
- Les bornes 1/50/200, la troncature a 51 schemas, les bornes des options, l'unique transaction couvrant count/page/agregats, la stabilite sous ecriture concurrente et la propagation de l'annulation sont toutes testees dans `ListDatasourcesTests`.
- `McpToolRunner` est teste pour `catalog-busy`, `catalog-unavailable`, `unexpected`, l'absence de fuite des messages SQLite/secrets, `StructuredContent == null`, `IsError == true` et la relance de l'annulation.
- Le test de non-exposition installe reellement `S3cr3t-Sentinel` dans `DATADICO_SECRET_CRM_PWD`, verifie sa presence dans le processus, controle le JSON structure et le texte, puis restaure systematiquement l'environnement.
- Le succes journalise la duree et le nombre d'elements sans arguments sensibles ; le test controle aussi l'absence de la source, de la description et de `db.internal` dans les journaux.

## Conformite

- **VSA / ADR-0003** : l'outil, le handler et les DTO restent dans `Features/Mcp/ListDatasources`. `Shared/Mcp` et `Shared/Catalog/CatalogTransactions` contiennent uniquement des mecanismes reutilisables par les autres outils/slices R3/R37.
- **Securite locale / ADR-0009 et ADR-0016** : US-25 n'ajoute ni listener ni route ; l'enregistrement unique est partage entre stdio et HTTP sous les protections existantes. Aucune decision ni modification ADR n'est requise.
- **Secrets / ADR-0008** : DTO en liste blanche ; `Host` sert uniquement au booleen `connectionConfigured`. Aucun champ de connexion, identifiant de secret, message pilote ni secret n'est expose ou journalise.
- **Contrat JSON / ADR-0005** : `datasource` expose la cle portable `Sources.Key`, la serialisation suit `McpJson` camelCase/nulls explicites, et le texte est identique au `structuredContent`.
- **Operations / ADR-0010** : `list_datasources` reste une lecture instantanee sans registre d'operation ; le jeton d'annulation atteint le protocole, le runner, les requetes, la transaction et le commit.
- **ADR-0007 / SDK** : outil officiel MCP enregistre une seule fois, annotations read-only/idempotent coherentes, schema d'entree/sortie valide.
- **Requetes et concurrence** : pagination keyset, `AsNoTracking`, `Take(limit + 1)`, agregats limites aux sources de la page, transaction de lecture unique. Aucun SQL brut ni concatenation SQL dans la slice.
- **Documentation** : README de slice present et liens valides. Le README n'a pas ete modifie pendant cette revue.
