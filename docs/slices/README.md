# Slices (user stories) - index

Chaque dossier contient `README.md` (statut, liens), `us.md` (story et criteres d'acceptation), `spec-technique.md` (redigee par l'agent architect) et `revue.md` (rapport du lead dev).

Workflow : [ADR-0014](../adr/0014-workflow-agents.md). Story map : [user-story-map.md](../spec/user-story-map.md).

## R1 - Schema portable

| Story | Titre | Slice code | Statut |
|---|---|---|---|
| [US-01](./R1/US-01-executable-autonome/README.md) | Utiliser un executable autonome | `Hosting/Startup` | Terminee |
| [US-02](./R1/US-02-interface-locale/README.md) | Ouvrir l'interface locale | `Hosting/EmbeddedUi` | Terminee |
| [US-05](./R1/US-05-declarer-source/README.md) | Declarer une source | `Sources/DeclareSource` | Terminee |
| [US-06](./R1/US-06-tester-connexion/README.md) | Tester la connexion et les droits | `Sources/TestConnection` | Terminee |
| [US-07](./R1/US-07-perimetre-extraction/README.md) | Choisir le perimetre d'extraction | `Sources/ListSchemas` | Terminee |
| [US-08](./R1/US-08-extraire-metadonnees/README.md) | Extraire les metadonnees fideles | `Extraction/ExtractSchema` | Terminee |
| [US-09](./R1/US-09-suivre-annuler-extraction/README.md) | Suivre, annuler et comprendre une extraction | `Operations/TrackOperation` | Terminee |
| [US-10](./R1/US-10-exporter-instantane/README.md) | Exporter un instantane technique | `Extraction/ExportSnapshot` | Terminee |
| [US-11](./R1/US-11-previsualiser-import/README.md) | Previsualiser un import hors ligne | `Import/PreviewImport` | Terminee |
| [US-12](./R1/US-12-import-atomique/README.md) | Confirmer un import atomique | `Import/ApplyImport` | Terminee |
| [US-13](./R1/US-13-associer-source-importee/README.md) | Associer explicitement une source importee | `Import/ResolveSource` | Terminee |
| [US-14](./R1/US-14-reimporter-sans-doublon/README.md) | Reimporter sans doublon | `Import/ApplyImport` | Terminee |
| [US-15](./R1/US-15-rechercher-catalogue/README.md) | Rechercher et lire le catalogue | `Catalog/BrowseCatalog` | Terminee |
| [US-35](./R1/US-35-proteger-configuration/README.md) | Proteger la configuration et les contenus | `Shared/Security` | Terminee |
| [US-36](./R1/US-36-diagnostiquer-operations/README.md) | Diagnostiquer les operations | `Operations/TrackOperation` | Terminee |

## R2 - Dictionnaire maintenable

| Story | Titre | Slice code | Statut |
|---|---|---|---|
| [US-16](./R2/US-16-documenter-sens-metier/README.md) | Documenter le sens metier | `Catalog/Annotate` | A specifier |
| [US-17](./R2/US-17-valeurs-et-indicateurs/README.md) | Decrire les valeurs et indicateurs | `Catalog/Annotate` | A specifier |
| [US-18](./R2/US-18-relation-metier/README.md) | Ajouter une relation metier | `Relations/BusinessRelations` | A specifier |
| [US-19](./R2/US-19-exporter-dictionnaire-enrichi/README.md) | Transporter le dictionnaire enrichi | `Export/ExportDictionary` | A specifier |
| [US-20](./R2/US-20-resoudre-conflit-annotation/README.md) | Resoudre un conflit d'annotation | `Import/ResolveConflicts` | A specifier |
| [US-21](./R2/US-21-derive-schema/README.md) | Examiner la derive du schema | `Sync/SchemaDrift` | A specifier |
| [US-22](./R2/US-22-objets-retires-reapparus/README.md) | Gerer les objets retires et reapparus | `Sync/RetiredObjects` | A specifier |
| [US-23](./R2/US-23-associer-renommage/README.md) | Associer un renommage explicitement | `Sync/RenameMapping` | A specifier |
| [US-24](./R2/US-24-retraits-perimetre/README.md) | Limiter les retraits au bon perimetre | `Sync/RetiredObjects` | A specifier |

## R3 - Contexte MCP

| Story | Titre | Slice code | Statut |
|---|---|---|---|
| [US-03](./R3/US-03-client-mcp-stdio/README.md) | Brancher un client MCP stdio | `Mcp/StdioHost` | A specifier |
| [US-25](./R3/US-25-mcp-list-datasources/README.md) | Decouvrir les sources par MCP | `Mcp/ListDatasources` | A specifier |
| [US-26](./R3/US-26-mcp-search-tables/README.md) | Rechercher des objets sans saturer le contexte | `Mcp/SearchTables` | A specifier |
| [US-27](./R3/US-27-mcp-get-tables-context/README.md) | Obtenir un contexte cible | `Mcp/GetTablesContext` | A specifier |
| [US-28](./R3/US-28-mcp-http/README.md) | Utiliser MCP HTTP avec les memes resultats | `Mcp/HttpTransport` | A specifier |
| [US-37](./R3/US-37-catalogue-concurrent/README.md) | Partager le catalogue sans perte concurrente | `Shared/Catalog` | A specifier |

## R4 - Analyse SQL

| Story | Titre | Slice code | Statut |
|---|---|---|---|
| [US-29](./R4/US-29-valider-requete/README.md) | Valider une requete dans son dialecte | `Analysis/ValidateSql` | A specifier |
| [US-30](./R4/US-30-limites-validation/README.md) | Distinguer les limites de validation | `Analysis/ValidateSql` | A specifier |
| [US-31](./R4/US-31-autoriser-plans/README.md) | Autoriser explicitement les plans | `Analysis/PlanSettings` | A specifier |
| [US-32](./R4/US-32-plan-estime-mysql/README.md) | Lire un plan estime MySQL | `Analysis/EstimatedPlan` | A specifier |
| [US-33](./R4/US-33-plan-estime-sqlserver/README.md) | Lire un plan estime SQL Server | `Analysis/EstimatedPlan` | A specifier |
| [US-34](./R4/US-34-diagnostics-analyse/README.md) | Lire les diagnostics et les absences de plan | `Analysis/AnalyzeSql` | A specifier |

## R5 - Exploitation durable

| Story | Titre | Slice code | Statut |
|---|---|---|---|
| [US-04](./R5/US-04-executer-comme-service/README.md) | Executer le programme comme service | `Hosting/ServiceMode` | A specifier |
| [US-38](./R5/US-38-sauvegarder-restaurer/README.md) | Sauvegarder et restaurer le dictionnaire | `Operations/BackupRestore` | A specifier |

## R6 - Filtres et tri des tableaux

| Story | Titre | Slice code | Statut |
|---|---|---|---|
| [US-45](./R6/US-45-filtrer-tableaux/README.md) | Filtrer les tableaux | Catalogue et tableaux Vue | En revue |
| [US-46](./R6/US-46-trier-tableaux/README.md) | Trier les tableaux | Catalogue et tableaux Vue | En revue |
