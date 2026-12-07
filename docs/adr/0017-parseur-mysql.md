# ADR-0017 - Parseur MySQL pour l'analyse SQL

- Statut : Proposee (a accepter avec ADR-0011 avant le passage de R4 en developpement)
- Date : 2026-12-07
- Complete : [ADR-0011](./0011-analyse-sql-et-plans-estimes.md) (point "parseur MySQL a selectionner")

## Contexte

R4 (US-29 a US-34) valide une seule requete de lecture dans le dialecte de la source sans l'executer. Pour SQL Server, ADR-0011 retient `Microsoft.SqlServer.TransactSql.ScriptDom` (Microsoft, MIT, NuGet 180.x, parseurs `TSql80` a `TSql170`). Pour MySQL, aucun parseur officiel .NET n'existe. Le parseur doit :

- reconnaitre la syntaxe MySQL 8.0 / 8.4 (versions supportees en R1) sans accepter ce que le serveur refuse, afin qu'une erreur de syntaxe produise `invalid` et non un faux `valid` ;
- produire un arbre exploitable (references, alias, CTE, sous-requetes) ;
- avoir une licence compatible avec la distribution d'un executable autonome (ADR-0002) ;
- etre maintenu et ne pas imposer de dependance d'execution supplementaire (Java, natif).

## Options evaluees

| Option | Couverture MySQL | Licence | Maintenance | Limites |
|---|---|---|---|---|
| A. Grammaire ANTLR4 `grammars-v4/sql/mysql/Oracle` (MySQLLexer.g4 / MySQLParser.g4, base C# `MySQLLexerBase`, `MySQLParserBase`, `SqlMode`) + `Antlr4.Runtime.Standard` 4.13.1 | Complete : derivee de la grammaire Yacc du serveur via MySQL Shell for VS Code, toutes versions >= 8.0, version serveur et `sql_mode` (ex. `ANSI_QUOTES`) reglables a l'execution | Grammaire BSD-3 (Oracle, 2025) ; runtime ANTLR BSD-3 | Grammaire synchronisee deux fois par an avec le serveur ; cible C# fournie dans grammars-v4 ; runtime stable | Arbre concret (parse tree) volumineux a parcourir ; code genere a produire avec l'outil ANTLR (Java) ; premiere analyse plus lente (deserialisation ATN) |
| B. Grammaire ANTLR4 `grammars-v4/sql/mysql/Positive-Technologies` | 5.6 / 5.7 / 8.0 partiel, ecrite d'apres la documentation | MIT | **Depreciee**, retrait annonce dans grammars-v4 (mi-2025) | Ecarts avec le serveur ; non maintenue |
| C. `SqlParserCS` (port C# de sqlparser-rs, NuGet 0.6.x) | Multi-dialectes (`MySqlDialect`), AST type | MIT | Actif (versions 2025-2026), un mainteneur principal | Volontairement permissif : "accepte des requetes que la base rejetterait, meme avec son dialecte" ; ne permet donc pas de conclure `invalid` sur la syntaxe ; couverture MySQL partielle (pas de commentaires executables, modes SQL) |
| D. General SQL Parser (Gudu Software) | Large | Commerciale | Active | Licence payante par poste/distribution, incompatible avec le modele de distribution |
| E. Sous-ensemble ecrit a la main | Limitee au sous-ensemble | Interne | A notre charge | Cout eleve, risque d'ecart avec le serveur ; repli prevu par ADR-0011 seulement a defaut d'option viable |

## Decision

- **Option A** : grammaire `grammars-v4/sql/mysql/Oracle` (commit epingle, reference dans l'en-tete des fichiers generes) et package `Antlr4.Runtime.Standard` 4.13.1.
- Le code C# genere (lexer, parser, visitor de base) et les classes de base C# de grammars-v4 sont **versionnes** dans `src/DataDico/Features/Analysis/ValidateSql/MySql/Grammar/` (dossier exclu de l'analyse de style). Le script `scripts/generate-mysql-parser.sh` (outil ANTLR 4.13.1, Java requis uniquement pour regenerer) documente la regeneration. Le build et l'image `tests/Dockerfile` ne requierent donc pas Java.
- Configuration a l'execution : `serverVersion` = version de la source issue du dernier instantane importe (`Sources.ServerVersion`, ex. `8.4.3` -> 80403), a defaut 80400 ; `sqlMode` = mode par defaut de MySQL 8.4 (sans `ANSI_QUOTES`). Le meme `sql_mode` est impose sur la connexion de plan pour eviter un ecart d'interpretation entre parseur et serveur.
- Strategie de prediction : SLL puis repli LL en cas d'erreur (`BailErrorStrategy` en SLL) ; ecouteur d'erreurs qui collecte ligne/colonne ; ecouteur d'entree de regle qui verifie le budget de temps et le jeton d'annulation.
- Une requete qui ne passe pas la grammaire est `invalid` (`syntax-error`). Une requete reconnue par la grammaire mais hors du sous-ensemble semantique supporte (voir spec US-29/US-30) est `unsupported`. Le sous-ensemble est defini dans les specs R4, pas dans la grammaire.
- Les commentaires executables `/*! ... */` sont refuses avant analyse (`executable-comment-forbidden`) : leur contenu depend de la version du serveur et pourrait diverger de ce que le parseur a vu.
- `THIRD-PARTY-NOTICES.md` mentionne la grammaire (BSD-3, Oracle), le runtime ANTLR (BSD-3) et ScriptDom (MIT).

## Consequences

- Couverture syntaxique alignee sur le serveur, ce qui permet de distinguer `invalid` et `unsupported`.
- Plusieurs dizaines de milliers de lignes de code genere dans le depot ; leur mise a jour est une tache explicite (regeneration + tests de non-regression R4).
- La premiere analyse MySQL apres demarrage est plus lente ; un prechauffage optionnel en tache de fond est autorise (voir spec US-29).
- Si la preuve de faisabilite (tests de US-29/US-30 sur le corpus `tests/DataDico.Tests/Features/Analysis/Corpus/mysql/`) echoue en couverture ou en performance (budget 2 s pour 64 Kio), l'option E (sous-ensemble controle, `unsupported` au-dela) redevient la decision, par un nouvel ADR.
