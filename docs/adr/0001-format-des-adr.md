# ADR-0001 - Format et cycle de vie des ADR

- Statut : Acceptee
- Date : 2026-12-07

## Contexte

Le projet est developpe par slices successives, en partie par des agents. Les decisions d'architecture doivent etre retrouvables et opposables lors des revues.

## Decision

- Un fichier par decision : `docs/adr/NNNN-titre-court.md`, numerotation croissante, jamais reutilisee.
- Sections : Contexte, Decision, Consequences, (Alternatives ecartees).
- Statuts : Proposee, Acceptee, Remplacee par ADR-xxxx, Abandonnee.
- Une spec technique de slice qui contredit un ADR doit proposer un nouvel ADR ; elle ne peut pas deroger silencieusement.
- L'index `docs/adr/README.md` est mis a jour avec chaque ADR.

## Consequences

Le lead dev rejette tout changement contraire a un ADR accepte sans ADR de remplacement.
