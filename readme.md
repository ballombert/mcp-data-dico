# Data Dico MCP

Dictionnaire de donnees local : extrait le schema (metadonnees uniquement) de bases MySQL et SQL Server, l'exporte dans un JSON portable et l'importe dans un catalogue SQLite consultable depuis une interface Vue embarquee. L'exposition MCP (stdio et HTTP) arrive en R3.

Etat : **R1 - Schema portable** (US-01, 02, 05 a 15, 35, 36). Voir la [story map](docs/spec/user-story-map.md).

## Lancer

```bash
datadico [serve] [--data-dir <dir>] [--port <1024-65535>]   # defaut : port 5178, http://127.0.0.1:5178
datadico --version
```

- Ecoute uniquement en loopback ([ADR-0009](docs/adr/0009-securite-locale-loopback.md)).
- Repertoire de donnees : `--data-dir`, sinon `DATADICO_DATA_DIR`, sinon le dossier applicatif de l'OS (`~/Library/Application Support/DataDico`, `%LOCALAPPDATA%\DataDico`, `$XDG_DATA_HOME/datadico`).
- Secrets ([ADR-0008](docs/adr/0008-secrets-externes.md)) : une source reference un secret par nom (`secretRef`). Valeur lue dans `DATADICO_SECRET_<REF>` (majuscules, `-` et `.` remplaces par `_`), sinon dans `<data-dir>/secrets.json` (droits `600` obligatoires). Le mot de passe n'est jamais stocke dans le catalogue ni dans le JSON exporte.

Depuis l'interface, creer une source et indiquer sa reference de secret, tester la connexion, choisir les schemas puis lancer l'extraction. L'operation permet de telecharger l'instantane JSON ou de previsualiser son import avant application dans le catalogue. Un bouton du catalogue permet aussi de choisir un JSON et de previsualiser son import hors ligne.

Exemple de fichier `<data-dir>/secrets.json` (a conserver hors du depot) :

```json
{"ma-source": "mot-de-passe-a-remplacer"}
```

Sur Unix, restreindre ses permissions avec `chmod 600 <data-dir>/secrets.json`. Les identifiants des services dans `docker-compose.yml` sont reserves aux tests locaux.

## Developper

Prerequis : .NET SDK 10, Node 22.

```bash
(cd src/DataDico.Web && npm ci && npm run build) # produit src/DataDico/wwwroot (embarque dans l'executable)
dotnet run --project src/DataDico -- --data-dir /tmp/datadico
```

Pour le developpement de l'interface, lancer `(cd src/DataDico.Web && npm run dev)` dans un autre terminal ; Vite proxifie `/api` vers l'hote .NET au port 5178.

`task run` lance l'application ; `task stop` l'arrete depuis un autre terminal, sans arreter les conteneurs.

## Tester ([ADR-0013](docs/adr/0013-tests-docker-compose.md))

```bash
docker compose run --rm --build tests            # Vitest + tests .NET + integration MySQL 8.4 et SQL Server 2022
docker compose up -d mysql mssql                  # bases seules pour lancer les tests depuis l'IDE
task db:up                                      # equivalent avec Task
```

Les resultats TRX sont ecrits dans `artifacts/test-results`. L'image SQL Server est `linux/amd64` : sur Apple Silicon, activer l'emulation Rosetta (Docker Desktop ou colima `--vm-type vz --vz-rosetta`).

## Publier (executable autonome, sans .NET ni Node sur la cible)

```bash
scripts/publish.sh [rid...]          # defaut : osx-arm64 osx-x64 linux-x64 linux-arm64 win-x64 -> artifacts/publish/<rid>
scripts/publish.ps1 [-Rids ...]
scripts/verify-published.sh          # lance le binaire publie (hote) et le binaire linux-x64 dans un conteneur sans .NET
```

### Version et release GitHub

La version courante est **0.1.0**. La source de verite est `<Version>` dans
`src/DataDico/DataDico.csproj` : elle determine notamment la version affichee
par `datadico --version` et `/api/health`.

Pour publier une nouvelle version stable :

1. Modifier `<Version>` selon le versionnement semantique `MAJEUR.MINEUR.CORRECTIF`, puis committer et pousser cette modification.
2. Creer et pousser le tag correspondant, par exemple `git tag v0.1.0` puis `git push origin v0.1.0`.
3. Le workflow verifie la correspondance entre le tag et le projet, construit et teste la version des executables, puis cree la release GitHub avec ses notes.

La release contient deux executables autonomes x64 : `datadico-linux-x64` et
`datadico-win-x64.exe`. Sous Linux, rendre le fichier executable avec
`chmod +x datadico-linux-x64`. Les autres architectures restent publiables
localement avec les scripts ci-dessus. Les tags de prerelease ne sont pas pris
en charge par ce workflow.

## Documentation

- Specifications : [fonctionnelles](docs/spec/specifications-fonctionnelles.md), [user stories](docs/spec/user-stories.md), [story map](docs/spec/user-story-map.md)
- Decisions : [ADR](docs/adr/README.md)
- Slices (une US = `us.md` + `spec-technique.md` + `README.md`, et `revue.md` apres revue) : [docs/slices](docs/slices/README.md)
- Workflow agents (orchestrateur, architecte, developpeur, lead dev) : [.github/agents](.github/agents) et [ADR-0014](docs/adr/0014-workflow-agents.md)
- Code : `src/DataDico/Features/<Domaine>/<Slice>/` (Vertical Slice Architecture, [ADR-0003](docs/adr/0003-vertical-slice-architecture.md)), chaque slice a un `README.md` renvoyant vers sa spec.

## Licence

[MIT](LICENSE) - Copyright (c) 2026 Beatrice Allombert.
