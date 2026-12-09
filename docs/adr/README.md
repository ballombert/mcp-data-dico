# Architecture Decision Records

Chaque ADR documente une decision structurante : contexte, decision, consequences. Une decision remplacee n'est pas supprimee : son statut devient `Remplacee par ADR-xxxx`.

| ADR | Titre | Statut |
|---|---|---|
| [0001](./0001-format-des-adr.md) | Format et cycle de vie des ADR | Acceptee |
| [0002](./0002-hote-dotnet-executable-autonome.md) | Hote .NET unique et executable autonome | Acceptee |
| [0003](./0003-vertical-slice-architecture.md) | Vertical Slice Architecture | Acceptee |
| [0004](./0004-catalogue-sqlite-ef-core.md) | Catalogue SQLite avec EF Core | Acceptee |
| [0005](./0005-contrat-json-portable.md) | Contrat JSON portable et identites | Acceptee |
| [0006](./0006-introspection-catalogues-systeme.md) | Introspection par catalogues systeme | Acceptee |
| [0007](./0007-mcp-sdk-officiel-deux-transports.md) | MCP via SDK officiel, stdio et Streamable HTTP | Acceptee |
| [0008](./0008-secrets-externes.md) | Secrets externes au catalogue | Acceptee |
| [0009](./0009-securite-locale-loopback.md) | Exposition locale et protection des requetes | Acceptee |
| [0010](./0010-operations-longues-et-instantanes.md) | Operations longues, instantanes et import en deux temps | Acceptee |
| [0011](./0011-analyse-sql-et-plans-estimes.md) | Analyse SQL et plans estimes | Proposee |
| [0012](./0012-frontend-vue-embarque.md) | Frontend Vue embarque | Remplacee par ADR-0018 |
| [0013](./0013-tests-docker-compose.md) | Tests executes dans Docker Compose | Acceptee |
| [0014](./0014-workflow-agents.md) | Workflow orchestrateur / architecte / developpeur / lead dev | Acceptee |
| [0015](./0015-annotations-versionnees-et-plan-import.md) | Annotations versionnees, dictionnaire enrichi et plan d'import partage | Proposee |
| [0016](./0016-protection-endpoint-mcp-http.md) | Protection locale de l'endpoint MCP HTTP | Proposee |
| [0017](./0017-parseur-mysql.md) | Parseur MySQL pour l'analyse SQL | Proposee |
| [0018](./0018-vuetify-et-gestion-des-tableaux.md) | Vuetify et gestion des tableaux | Acceptee |
