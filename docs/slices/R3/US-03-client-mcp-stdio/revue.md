# Revue lead dev - US-03 (boucle 2)

**Date : 2026-12-08**

**Verdict : Approuvee**

## Synthese

Les deux corrections bloqueantes de la boucle precedente sont implementees et couvertes par des tests processus. Le serveur n'annonce plus `logging`, rejette explicitement `logging/setLevel`, et l'annulation par SIGTERM/Ctrl+C est enregistree avant la migration puis propagee jusqu'a son terme. La story, sa specification, les ADR applicables et la documentation sont conformes.

## Corrections de la boucle 1 revalidees

### B1 - Capability et handler `logging`

- `src/DataDico/Shared/Mcp/McpServerSetup.cs:34-40` limite les capabilities annoncees a `tools`, remplace les handlers par une configuration explicite et ajoute les filtres MCP.
- `src/DataDico/Shared/Mcp/McpServerSetup.cs:48-74` refuse `logging/setLevel` avec l'erreur JSON-RPC `MethodNotFound` et retire defensivement `logging` de la reponse `initialize`.
- `tests/DataDico.Tests/Process/StdioProcessTests.cs:128-182` verifie en processus reel la presence de `capabilities.tools`, l'absence de `capabilities.logging`, le code `-32601` pour `logging/setLevel` et la sortie propre.

### B2 - Signaux pendant la migration

- `src/DataDico/Features/Mcp/StdioHost/StdioHostRunner.cs:11-28` cree le gestionnaire d'arret avant la construction de l'hote et transmet son token a `MigrateAsync` puis a `host.RunAsync`; l'annulation due au signal revient avec le code 0.
- `src/DataDico/Features/Mcp/StdioHost/StdioHostRunner.cs:68-108` enregistre Ctrl+C des l'entree du runner et SIGTERM sur Unix, empeche leur terminaison brutale et nettoie les enregistrements.
- `tests/DataDico.Tests/Process/StdioProcessTests.cs:231-268` maintient le verrou `catalog.migrate.lock`, envoie SIGTERM puis SIGINT avant le demarrage du transport, et exige un code 0 en moins de 5 s ainsi qu'un stdout vide.

## Commandes executees

| Commande | Resultat reel |
|---|---|
| `dotnet test` | Reussi. `DataDico.Tests` : 301/301 ; `DataDico.IntegrationTests` : 22 ignores faute de variables locales, 0 echec. |
| `docker compose run --rm tests` | Reussi. `DataDico.IntegrationTests` : 22/22 ; `DataDico.Tests` : 301/301 ; 0 echec. |
| `dotnet test tests/DataDico.Tests/DataDico.Tests.csproj --filter 'FullyQualifiedName~StdioProcessTests.Initialize_advertises_only_tools_and_rejects_logging_set_level\|FullyQualifiedName~StdioProcessTests.Signal_during_catalog_migration_exits_cleanly' --no-restore` | Reussi : 3/3 tests processus, correspondant a B1 et aux deux signaux de B2. |
| Mutation isolee B1 dans une copie `/tmp` : suppression des capabilities/handlers/filtres `logging`, puis execution du test `Initialize_advertises_only_tools_and_rejects_logging_set_level` | Echec attendu : assertion sur l'absence de `capabilities.logging`, 1 test echoue. Copie supprimee. |
| Mutation isolee B2 dans une copie `/tmp` : remplacement du token d'arret par `default` dans `MigrateAsync`, puis execution de `Signal_during_catalog_migration_exits_cleanly` | Echec attendu pour SIGTERM et SIGINT : expiration `WaitForExitAsync` a 5 s, 2 tests echouent. Copie supprimee et processus temporaires arretes. |
| Validation Python des liens Markdown locaux US-03, `StdioHost` et guide client | Reussie : 0 lien invalide. |

## Conformite

- **US/specifications** : negociation MCP et outils livres sans Vue, resolution du repertoire conforme a `serve`, migration avant transport, stdout exclusivement JSON-RPC, codes de sortie 0/1/2/3/4, fermeture de stdin, SIGTERM et Ctrl+C conformes.
- **ADR-0002/0003 (hote et VSA)** : un seul executable ; implementation de la slice dans `Features/Mcp/StdioHost`. `Shared/Mcp` est justifie car il est partage par les hotes stdio/HTTP et par plusieurs outils R3 ; aucune slice n'appelle un handler d'une autre.
- **ADR-0004/0007/0013** : catalogue SQLite/EF Core, SDK MCP officiel, transport stdio du SDK, tests unitaires/processus et suite Docker conformes.
- **ADR-0005 (contrat JSON)** : JSON-RPC et DTO MCP utilisent `System.Text.Json`/le contrat SDK ; seules des representations DTO explicites sont exposees, sans identifiant SQLite ni donnee de connexion.
- **ADR-0008 (secrets)** : le mode stdio ne resout ni ne requiert de secret ; aucune chaine de connexion, identifiant ou message brut contenant un secret n'est journalise ou retourne.
- **ADR-0009 (securite locale)** : aucun Kestrel, endpoint HTTP ou middleware web n'est enregistre par l'hote stdio. La garde locale ne s'applique qu'au transport HTTP, dans son perimetre propre.
- **ADR-0010 (operations)** : l'unique operation de demarrage est asynchrone, annulee par le token relie aux signaux et bornee par le verrou de migration ; aucune ecriture d'operation ou persistance en memoire n'est introduite.
- **Correction/concurrence** : attente du verrou annulee proprement, nettoyage de l'hote et de la session, timeout d'arret de 5 s. Aucune transaction MCP ni requete SQL construite a partir d'une entree utilisateur n'est ajoutee ; EF Core et les requetes SQLite statiques restent utilises.

## Constats bloquants

- Aucun.

## Constats non bloquants

- Aucun.

## Documentation

Le README de slice est present, les README `StdioHost` et guide client documentent la commande, les chemins, stderr/stdout et les codes de sortie, et tous les liens locaux valides. Aucun README n'a ete modifie pendant cette revue ; aucun commit n'a ete cree.
