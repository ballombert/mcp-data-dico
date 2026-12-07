# ADR-0010 - Operations longues, instantanes et import en deux temps

- Statut : Acceptee
- Date : 2026-12-07

## Decision

- Les extractions sont des operations asynchrones suivies par un registre en memoire (`OperationRegistry`) : etats `pending`, `running`, `succeeded`, `failed`, `cancelled`, etape courante, compteurs, erreur categorisee et `correlationId`.
- Une extraction reussie ecrit son instantane dans `<data-dir>/snapshots/<operationId>.json` (ecriture temporaire puis renommage atomique). Elle ne modifie jamais le catalogue.
- L'import est en deux temps :
  1. `POST /api/imports/preview` : valide le document (fichier ou instantane), resout la source, calcule le diff, conserve l'apercu en memoire (TTL 30 min) avec la revision de la source.
  2. `POST /api/imports/{previewId}/apply` : verifie que la revision n'a pas change (sinon `409 preview-stale`), applique dans une transaction unique, incremente la revision.
- L'annulation n'est plus prise en compte apres le debut du commit ; le resultat indique alors `applied`.
- Les operations et apercus ne survivent pas a un redemarrage ; les instantanes sur disque oui.

## Consequences

Pas de file de travail persistante en R1 ; suffisant pour un outil local mono-poste.
