# Revue lead dev - US-26 (finale)

**Verdict : Approuvee.**

Les correctifs releves dans la precedente revue sont presents dans le code, les tests persistants et la specification. L'encodage des filtres est canonique et non ambigu, l'empreinte fait 128 bits, la cle HMAC fait 32 octets, ses permissions Unix et sa longueur sont verifiees et le replay entre filtres contenant des retours a la ligne est rejete.

## Commandes executees et resultats reels

- `dotnet test tests/DataDico.Tests/DataDico.Tests.csproj --no-restore --filter 'FullyQualifiedName~SearchTablesTests|FullyQualifiedName~McpCursorTests|FullyQualifiedName~StdioProcessTests.Authenticated_cursors_work_across_distinct_processes'` : code 0, 41/41 tests reussis.
- `dotnet test DataDico.slnx` : code 0, 389/389 tests `DataDico.Tests` reussis ; 22/22 tests d'integration ignores sans variables de bases.
- `docker compose run --rm tests` initial, avec l'image Docker existante : code 1 ; tests d'integration 22/22 reussis, suite unitaire 383/384, unique echec transitoire `StdioProcessTests.Initialize_advertises_only_tools_and_rejects_logging_set_level` apres 5 s sans reponse JSON-RPC. L'image contenait encore 384 tests, contre 389 dans les sources.
- `docker compose build tests` : code 0, reconstruction depuis les sources courantes ; Web 26/26, build .NET reussi.
- `docker compose run --rm tests` sur l'image reconstruite : code 0 ; 22/22 tests d'integration et 389/389 tests unitaires/processus reussis.
- Revalidation apres restauration de la mutation : filtre cible curseurs 11/11 reussis.
- Mutation temporaire restauree de `SearchTablesHandler` pour remettre l'ancien encodage ambigu `q=...\nd=...\ns=...\nk=...` : `Cursor_filters_with_newlines_do_not_collide` echoue comme attendu (0/1, le replay de filtres est accepte), ce qui confirme que le test detecte la regression.
- Validation locale des liens Markdown des README, `us.md` et `spec-technique.md` : 11/11 valides.

## Constats bloquants

Aucun.

## Constats non bloquants

Aucun.

## Conformite

- **Criteres et spec US-26** : recherche multi-champs et multi-mots, resumes bornes sans colonnes, exclusion des objets ignores/retires, limites, keyset et continuation sans perte sont implementes et couverts. La relecture d'un curseur verifie les memes filtres, le checkpoint et son empreinte.
- **VSA / ADR-0003** : l'outil, le handler, les DTO, le README et les tests restent dans `Features/Mcp/SearchTables`. `McpCursor`, `McpCursorSigner` et les limites sont partages car utilises par US-25 et US-26.
- **Securite locale / ADR-0009** : aucun endpoint HTTP ni nouvelle exposition n'est ajoute ; les annotations MCP sont read-only, idempotentes, non destructives et closed-world. Les erreurs catalogue sont categorisees sans details SQLite.
- **Secrets / ADR-0008** : la cle HMAC aleatoire de 32 octets est locale au `data-dir`, jamais retournee ni journalisee ; creation et reparation des permissions Unix a `0600`, nettoyage du fichier temporaire et rejet des longueurs invalides sont testes.
- **Contrat JSON / ADR-0005** : camelCase, identites source par `Key`, noms ordinaux et `qualifiedName` borne a 1205 et repassable ; aucun hote, identifiant de connexion, secret ou champ de colonne/relation n'est expose.
- **Operations / ADR-0010** : transaction de lecture courte, annulation propagee jusqu'au commit, aucune operation longue ou modification du catalogue.
- **SQL, bornes et concurrence** : EF parametre uniquement, jokers `LIKE` echappes, collation ordinale stable, limites 200/5 mots/300/50/200/1024 verifiees. Les pages emises sous un parcours reel et entre processus distincts reutilisent le meme mecanisme de signature.
- **Documentation** : README de slice et README de code presents ; liens valides. La specification documente l'encodage canonique JSON et l'empreinte SHA-256 tronquee a 128 bits ; les contraintes de cle et leurs regressions sont couvertes par les tests persistants de `McpCursor` et des processus stdio.
