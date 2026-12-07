# ADR-0009 - Exposition locale et protection des requetes

- Statut : Acceptee
- Date : 2026-12-07

## Decision

- Kestrel ecoute uniquement `127.0.0.1` (et `[::1]`), port 5178 par defaut.
- Middleware `LocalRequestGuard` :
  - rejette (403) une adresse distante non loopback ;
  - rejette (400) un en-tete `Host` autre que `localhost`, `127.0.0.1`, `[::1]` (protection DNS rebinding) ;
  - pour toute methode non sure (POST, PUT, PATCH, DELETE) : exige `Origin` absent ou de meme origine, et l'en-tete `X-DataDico-Request: 1` (impossible a envoyer depuis un formulaire intersite sans preflight CORS).
- Aucune politique CORS n'est activee.
- Localhost n'est pas une authentification : le mode suppose un poste et des utilisateurs locaux de confiance.

## Consequences

Le frontend Vue ajoute systematiquement `X-DataDico-Request`. Un acces reseau futur exigera un nouvel ADR (authentification).
