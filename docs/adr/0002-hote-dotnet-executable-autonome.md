# ADR-0002 - Hote .NET unique et executable autonome

- Statut : Acceptee
- Date : 2026-12-07

## Contexte

Le produit doit etre distribue sans runtime .NET ni Node.js, fonctionner en service local (interface, API, MCP HTTP) et en processus MCP stdio lance par un client.

## Decision

- .NET 10 (LTS), ASP.NET Core, un seul projet hote `src/DataDico`.
- Un seul executable, deux modes :
  - `datadico serve [--data-dir <dir>] [--port <port>]` : Vue + API REST (+ MCP HTTP a partir de R3).
  - `datadico mcp stdio [--data-dir <dir>]` : livre en R3 ; stdout reserve au protocole.
- Publication `dotnet publish -r <rid> --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true`.
- Cibles : `osx-arm64`, `osx-x64`, `linux-x64`, `linux-arm64`, `win-x64`.
- Repertoire de donnees externe (catalogue, instantanes, secrets) : `--data-dir`, sinon `DATADICO_DATA_DIR`, sinon repertoire applicatif utilisateur de l'OS (`~/Library/Application Support/DataDico`, `$XDG_DATA_HOME/datadico`, `%LOCALAPPDATA%\DataDico`).
- Pas de Native AOT (EF Core et reflexion du SDK MCP).

## Consequences

- Les executables sont volumineux (runtime embarque) ; acceptable pour un outil local.
- La bibliotheque native SQLite est extraite au demarrage ; le compte de service doit pouvoir ecrire dans son repertoire temporaire.
- Le fonctionnement en service est documente par OS (systemd, launchd, Windows Service) sans installation privilegiee automatique.
