# Spec technique - US-04 - Executer le programme comme service

| Champ | Valeur |
|---|---|
| Story | [US-04](./us.md) |
| Increment | R5 |
| Statut | Prete |
| ADR | 0002, 0004, 0007, 0008, 0009 |
| Architecture commune | [ARCHITECTURE-R5](../ARCHITECTURE-R5.md) |
| Slice code | `src/DataDico/Features/Hosting/ServiceMode` |

## Fichiers

- `Features/Hosting/ServiceMode/ServiceModeExtensions.cs` : `builder.Host.UseWindowsService(o => o.ServiceName = "DataDico")` et `builder.Host.UseSystemd()` (sans effet hors gestionnaire de services) ; `HostOptions.ShutdownTimeout = 20 s`.
- `ServiceMode/GracefulShutdownService.cs` (`IHostedService` enregistre en premier pour etre arrete en dernier) : checkpoint WAL, `ClearAllPools`, journal d'arret.
- `ServiceMode/README.md`.
- `Features/Hosting/Startup/AppHost.cs` : appel de `AddServiceMode()` pour `serve` uniquement (pas pour `mcp stdio`, pas pour `backup`/`restore`) ; prise du verrou d'instance partage (`Shared/Catalog/InstanceLock`, ARCHITECTURE-R5).
- `Shared/Operations/OperationRegistry.cs` : `CancelAllAsync(reason: "shutdown")` appele sur `ApplicationStopping`.
- `DataDico.csproj` : `Microsoft.Extensions.Hosting.Systemd` et `Microsoft.Extensions.Hosting.WindowsServices` (10.0.x).
- `deploy/systemd/datadico.service`, `deploy/launchd/com.datadico.serve.plist`, `deploy/windows/install-service.ps1`.
- `docs/operations/service.md`, `docs/operations/recette-service.md`.
- `tests/service/systemd/Dockerfile`, `run.sh` ; service compose `service-tests` (profil `service`).

## Contrats

Aucun nouvel endpoint ni commande : le service execute `datadico serve --data-dir <dir> [--port <p>]`. Disponibles une fois demarre : interface `http://localhost:<port>/`, API `/api/*`, MCP Streamable HTTP `/mcp` (R3), `GET /api/health`.

Le programme n'expose **aucune** commande d'installation (`install`, `install-service`, `uninstall`) : une telle commande est inconnue (code 2).

## Regles / Algorithme

### Integration gestionnaires

- systemd : `UseSystemd` active la notification `READY=1` (unite `Type=notify`) et le format de journal compatible journald ; `STOPPING=1` a l'arret.
- Windows : `UseWindowsService` gere `ServiceBase` (start/stop), fixe le content root a `AppContext.BaseDirectory` (les services demarrent dans `System32`) et ajoute le journal d'evenements Windows (avertissements et erreurs).
- launchd : aucune integration specifique ; arret par `SIGTERM` (gere par l'hote generique), `ExitTimeOut` 30 s dans le plist.
- `serve` n'ouvre jamais de navigateur (comportement R1 conserve) ; aucune interaction console requise ; l'URL est ecrite dans le journal.
- Le repertoire de donnees doit etre passe par `--data-dir` dans toutes les configurations documentees ; au demarrage en service (detecte par `WindowsServiceHelpers.IsWindowsService()` / `SystemdHelpers.IsSystemdService()`), un avertissement est journalise si ni `--data-dir` ni `DATADICO_DATA_DIR` ne sont fournis.

### Arret propre et redemarrage

1. Signal d'arret (systemd `SIGTERM`, launchd `SIGTERM`, SCM Stop).
2. `ApplicationStopping` : Kestrel cesse d'accepter ; `OperationRegistry.CancelAllAsync("shutdown")` (extractions -> `cancelled`, fichiers temporaires supprimes, catalogue non touche, ADR-0010) ; un import en cours de commit termine sa transaction.
3. `GracefulShutdownService.StopAsync` : `PRAGMA wal_checkpoint(TRUNCATE)` (busy_timeout 2 s, echec journalise sans bloquer), `SqliteConnection.ClearAllPools()`, liberation du verrou d'instance, journal `Arret propre`.
4. Code de sortie 0. Toute ecriture commise avant l'arret est dans `catalog.db` (+ WAL eventuel) et retrouvee au redemarrage (SQLite WAL est durable a chaque commit ; le checkpoint n'est qu'une optimisation).

### Exemples fournis (contenu impose)

`deploy/systemd/datadico.service` :

```ini
[Unit]
Description=Data Dico MCP (interface, API et MCP HTTP locaux)
After=network-online.target
Wants=network-online.target

[Service]
Type=notify
User=datadico
Group=datadico
ExecStart=/opt/datadico/datadico serve --data-dir /var/lib/datadico --port 5178
EnvironmentFile=-/etc/datadico/secrets.env
Environment=DOTNET_BUNDLE_EXTRACT_BASE_DIR=/var/lib/datadico/.bundle
StateDirectory=datadico
StateDirectoryMode=0700
WorkingDirectory=/var/lib/datadico
Restart=on-failure
RestartSec=5
RestartPreventExitStatus=2 3
TimeoutStopSec=30
NoNewPrivileges=true
ProtectSystem=strict
ProtectHome=true
PrivateTmp=true
ReadWritePaths=/var/lib/datadico

[Install]
WantedBy=multi-user.target
```

(`/etc/datadico/secrets.env` : `DATADICO_SECRET_<REF>=...`, proprietaire root, droits 600 ; `DOTNET_BUNDLE_EXTRACT_BASE_DIR` repond a la consequence d'ADR-0002 sur l'extraction des bibliotheques natives.)

`deploy/launchd/com.datadico.serve.plist` (LaunchAgent utilisateur, `~/Library/LaunchAgents/`) : `Label` = `com.datadico.serve`, `ProgramArguments` = [`/usr/local/bin/datadico`, `serve`, `--data-dir`, `~/Library/Application Support/DataDico` developpe en chemin absolu, `--port`, `5178`], `RunAtLoad` true, `KeepAlive` { `SuccessfulExit` false }, `ExitTimeOut` 30, `StandardOutPath`/`StandardErrorPath` `~/Library/Logs/DataDico/serve.log`, `ProcessType` `Background`. Commandes documentees : `launchctl bootstrap gui/$(id -u) <plist>`, `launchctl kickstart -k gui/$(id -u)/com.datadico.serve`, `launchctl bootout gui/$(id -u)/com.datadico.serve`. Variante LaunchDaemon (`/Library/LaunchDaemons`, cle `UserName`) decrite sans fichier fourni.

`deploy/windows/install-service.ps1` (exemple a executer par l'administrateur, PowerShell eleve) :

```powershell
$bin = 'C:\Program Files\DataDico\datadico.exe'
$data = 'C:\ProgramData\DataDico'
New-Item -ItemType Directory -Force -Path $data | Out-Null
New-Service -Name DataDico -DisplayName 'Data Dico MCP' -StartupType Automatic `
  -BinaryPathName "`"$bin`" serve --data-dir `"$data`" --port 5178"
sc.exe config DataDico obj= "NT SERVICE\DataDico"
icacls $data /inheritance:r /grant:r "NT SERVICE\DataDico:(OI)(CI)M" "BUILTIN\Administrators:(OI)(CI)F"
sc.exe failure DataDico reset= 86400 actions= restart/5000/restart/5000//
Start-Service DataDico
```

Equivalent `sc.exe create DataDico binPath= "..." start= auto` documente ; desinstallation `Stop-Service DataDico; sc.exe delete DataDico`. Secrets : `secrets.json` dans `$data` (ACL restreinte) ou variables d'environnement du service (`HKLM\SYSTEM\CurrentControlSet\Services\DataDico\Environment`, REG_MULTI_SZ).

### Documentation `docs/operations/service.md`

Pour chaque OS : prerequis (binaire publie, compte dedie), creation du repertoire de donnees et droits, installation (commandes explicites de l'administrateur), demarrage/arret/statut, journaux (`journalctl -u datadico`, fichier launchd, Observateur d'evenements), verification (`curl http://localhost:5178/api/health`, configuration d'un client MCP HTTP `http://localhost:5178/mcp`), mise a jour du binaire (arret, remplacement, demarrage ; catalogue conserve), desinstallation, limites : processus `mcp stdio` lances par un autre utilisateur que le compte de service n'ont pas acces au repertoire de donnees (recommander MCP HTTP en mode service), secrets a configurer pour le compte de service.

## Limites chiffrees

Arret : `ShutdownTimeout` 20 s cote hote, `TimeoutStopSec`/`ExitTimeOut` 30 s cote gestionnaire ; checkpoint WAL : 2 s max ; redemarrage systemd apres echec : 5 s, pas de redemarrage pour codes 2 et 3.

## Frontend

Aucun changement.

## Securite

- Aucune installation, elevation ou ecriture systeme par le programme ; les exemples sont executes explicitement par l'administrateur.
- Ecoute loopback uniquement (ADR-0009) ; le service ne change pas cette regle.
- Compte non privilegie (`datadico`, LaunchAgent utilisateur, `NT SERVICE\DataDico`) ; repertoire de donnees 700 / ACL restreinte.
- Secrets fournis par fichier d'environnement protege ou `secrets.json` 600, jamais dans la ligne de commande du service (ADR-0008).

## Tests

| Critere | Test |
|---|---|
| CA1 service configure et demarre -> web et MCP HTTP disponibles sans navigateur | `tests/service/systemd/run.sh` (profil compose `service`) : installe le binaire `linux-x64` publie et `deploy/systemd/datadico.service`, `systemd-analyze verify`, `systemctl start datadico`, attend `systemctl is-active` = `active` (prouve `READY=1`), `GET /api/health` 200, `GET /` contient `<div id="app">`, `POST /mcp` `initialize` puis `tools/list` (en-tetes MCP) reussis, aucun processus navigateur (`xdg-open`, `x-www-browser`) lance (`ps`) ; `ServiceModeTests.Serve_registers_systemd_and_windows_lifetimes` (unitaire : services `SystemdLifetime`/`WindowsServiceLifetime` enregistres selon helpers simules) ; recette manuelle launchd et Windows (`docs/operations/recette-service.md`, cases a cocher memes verifications). |
| CA2 arret propre puis redemarrage -> meme catalogue | `run.sh` : creation d'une source via API, `systemctl stop` (`ExecMainStatus=0`, journal `Arret propre`), `systemctl start`, la source est relue ; `GracefulShutdownTests.Sigterm_stops_cleanly_and_catalog_persists` (processus, Unix : source creee, `kill -TERM`, code 0 en moins de 20 s, WAL vide apres checkpoint, redemarrage et relecture) ; `GracefulShutdownTests.Running_extraction_is_cancelled_on_shutdown` (introspecteur factice lent : etat `cancelled`, aucun instantane, catalogue inchange). |
| CA2 pas d'installation privilegiee sans action explicite | `CommandLineTests.No_service_install_command_exists` (`install`, `install-service`, `uninstall` -> code 2) ; `ServiceDeployFilesTests.Samples_use_serve_with_explicit_data_dir` (unite, plist, script : `serve` + `--data-dir`, aucun `--open`) ; `ServiceDeployFilesTests.Launchd_plist_is_well_formed` (XML, `DtdProcessing.Ignore`, cles requises) ; `ServiceDeployFilesTests.Systemd_unit_prevents_restart_on_usage_and_version_errors` (`RestartPreventExitStatus=2 3`). |
| Avertissement data-dir | `ServiceModeTests.Service_without_data_dir_logs_warning` (helpers simules). |

## Hors perimetre

Installeurs (MSI, pkg, deb/rpm), signature des binaires, mise a jour automatique, exposition reseau non loopback, interface d'administration du service.
