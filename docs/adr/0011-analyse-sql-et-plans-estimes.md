# ADR-0011 - Analyse SQL et plans estimes

- Statut : Acceptee (R4 autorise avec preuve de faisabilite testee sur le corpus MySQL)
- Date : 2026-12-07

## Decision proposee

- T-SQL : `Microsoft.SqlServer.TransactSql.ScriptDom`.
- MySQL : parseur a selectionner (couverture, licence, maintenance) ; a defaut, sous-ensemble controle et statut `unsupported` hors de ce sous-ensemble.
- Statuts : `valid`, `invalid`, `unsupported`, `indeterminate`.
- Plans : SQL Server `SET SHOWPLAN_XML ON` sur connexion dediee jetee apres usage ; MySQL `EXPLAIN FORMAT=JSON`. Jamais `EXPLAIN ANALYZE` ni execution.
- Plans desactives par defaut ; activation par source + demande explicite.

## A confirmer

Choix du parseur MySQL et sous-ensemble supporte ; nouvel ADR d'acceptation avant implementation de R4.

## Suivi

- 2026-12-07 : choix du parseur MySQL propose dans [ADR-0017](./0017-parseur-mysql.md) (grammaire ANTLR4 Oracle + Antlr4.Runtime.Standard) ; la decision ci-dessus est inchangee.
