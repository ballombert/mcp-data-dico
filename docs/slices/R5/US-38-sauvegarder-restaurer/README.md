# US-38 - Sauvegarder et restaurer le dictionnaire

| Champ | Valeur |
|---|---|
| Increment | R5 - Exploitation durable |
| Statut | Bloquee |
| Blocage | R4 doit etre Terminee avant le passage de R5 en developpement. |
| Exigences | EF-15. |
| Dependances | [US-37](../../R3/US-37-catalogue-concurrent/README.md) |
| Slice code | [`src/DataDico/Features/Operations/BackupRestore`](../../../../src/DataDico/Features/Operations/BackupRestore/README.md) |

## Documents

- [User story et criteres d'acceptation](./us.md)
- [Spec technique](./spec-technique.md)
- [Revue lead dev](./revue.md)

## Resume

En tant qu'administrateur, je veux sauvegarder puis restaurer le catalogue afin de recuperer le travail de documentation.
