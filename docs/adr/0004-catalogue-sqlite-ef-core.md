# ADR-0004 - Catalogue SQLite avec EF Core

- Statut : Acceptee
- Date : 2026-12-07

## Contexte

Le dictionnaire doit etre local, portable, sauvegardable et partage entre le service web et plusieurs processus MCP stdio.

## Decision

- Fichier unique `<data-dir>/catalog.db`, EF Core SQLite.
- Mode WAL, `busy_timeout` borne (5 s par defaut), transactions courtes.
- Migrations EF Core versionnees dans le depot ; appliquees au demarrage sous verrou applicatif (`<data-dir>/catalog.migrate.lock`). Une base de version superieure au binaire bloque le demarrage avec diagnostic.
- Colonnes, objets et sources sont des tables relationnelles (cibles d'annotations en R2). Contraintes et index d'un objet sont stockes en colonnes JSON (`ToJson`) de l'objet : ils sont lus et remplaces en bloc.
- `Source.Revision` sert de jeton de concurrence optimiste pour les imports ; les entites annotees en R2 portent leur propre jeton.
- Les annotations humaines (R2) sont stockees dans des colonnes distinctes des commentaires natifs.

## Consequences

- Pas de serveur de base a deployer.
- Les ecritures sont serialisees par SQLite ; les longues operations (extraction) n'ecrivent jamais dans le catalogue, seul l'import le fait, en une transaction.
