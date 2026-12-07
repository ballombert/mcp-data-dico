# ADR-0008 - Secrets externes au catalogue

- Statut : Acceptee
- Date : 2026-12-07

## Decision

- Une source stocke une **reference** de secret (`secretRef`, ex. `crm-prod`), jamais le mot de passe.
- Resolution, dans l'ordre : variable d'environnement `DATADICO_SECRET_<REF>` (REF en majuscules, `-` et `.` remplaces par `_`), puis `<data-dir>/secrets.json` (`{ "crm-prod": "..." }`).
- Sur Unix, `secrets.json` doit avoir des droits `600` ; sinon il est ignore avec avertissement.
- Les erreurs de connexion sont categorisees et reformulees ; aucune chaine de connexion ni message brut contenant un secret n'est renvoye ou journalise.
- Hote, port, base et utilisateur sont des parametres de configuration locale, exclus des exports JSON et des reponses MCP.

## Consequences

Une rotation de secret ne demande aucun reimport ; une sauvegarde du catalogue ne contient aucun secret.
