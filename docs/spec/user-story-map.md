# User story map - Data Dico MCP

Statut : proposition a valider avant implementation.

References : [specifications fonctionnelles](./specifications-fonctionnelles.md), [backlog detaille](./user-stories.md).

## 1. Colonne vertebrale du parcours

```text
Demarrer
  -> Declarer une source
  -> Extraire et transporter le schema
  -> Importer et comprendre le catalogue
  -> Enrichir et maintenir le dictionnaire
  -> Fournir le contexte a une IA
  -> Verifier une requete
  -> Exploiter durablement
```

Entree alternative : un utilisateur possedant deja un JSON entre directement par l'import, sans connexion a la base source.

## 2. Carte par activite et tache

| Activite | Taches utilisateur | Stories |
|---|---|---|
| Demarrer | Installer un binaire autonome ; ouvrir Vue ; choisir le repertoire persistant | US-01, US-02 |
| Declarer une source | Renseigner la source ; tester les droits ; choisir le perimetre | US-05, US-06, US-07 |
| Extraire et transporter | Extraire les metadonnees ; suivre/annuler ; exporter un instantane | US-08, US-09, US-10 |
| Importer et comprendre | Valider le fichier ; confirmer atomiquement ; associer la source ; reimporter ; rechercher | US-11, US-12, US-13, US-14, US-15 |
| Enrichir | Documenter ; decrire valeurs et indicateurs ; ajouter les relations ; exporter le dictionnaire | US-16, US-17, US-18, US-19 |
| Organiser les domaines (propose) | Gerer l'arborescence et son apparence ; affecter individuellement ou en masse ; fusionner ; partager | US-39, US-40, US-41, US-42, US-43, US-44 |
| Parcourir les tableaux (propose) | Combiner les filtres ; trier ; reinitialiser sans perdre les choix ni la selection | US-45, US-46 |
| Maintenir | Resoudre les conflits ; examiner la derive ; traiter retraits et retours ; associer un renommage ; respecter le perimetre | US-20, US-21, US-22, US-23, US-24 |
| Fournir le contexte IA | Brancher stdio ; lister les sources ; rechercher ; demander le contexte ; brancher HTTP | US-03, US-25, US-26, US-27, US-28 |
| Verifier une requete | Valider ; comprendre les limites ; autoriser les plans ; plans MySQL/SQL Server ; lire les erreurs | US-29, US-30, US-31, US-32, US-33, US-34 |
| Exploiter durablement | Installer le service ; proteger ; diagnostiquer ; supporter la concurrence ; sauvegarder/restaurer | US-04, US-35, US-36, US-37, US-38 |

## 3. Decoupage en increments verticaux

Tous les increments appartiennent au perimetre global confirme. Le premier n'est pas une reduction definitive du produit.

Les stories US-39 a US-44 sur les [domaines](./gestion-domaines.md) restent a planifier. Les stories US-45 et US-46 constituent R6, en revue ; voir la [specification des tableaux](./filtres-tris-tableaux.md).

| Increment | Resultat utilisable | Stories incluses | Demonstration de sortie |
|---|---|---|---|
| R1 - Schema portable | Application locale : MySQL/SQL Server -> JSON -> SQLite, import hors ligne et consultation Vue | US-01, US-02, US-05, US-06, US-07, US-08, US-09, US-10, US-11, US-12, US-13, US-14, US-15, US-35, US-36 | Extraire une source de chaque moteur, exporter, importer sans connexion, rechercher une table et retrouver les contraintes composites. Un JSON invalide ne modifie rien. |
| R2 - Dictionnaire maintenable | Documentation metier, portabilite enrichie et synchronisation sans perte | US-16, US-17, US-18, US-19, US-20, US-21, US-22, US-23, US-24 | Documenter une colonne, exporter/reimporter, modifier la source puis synchroniser sans perdre l'annotation ; signaler retraits et relations orphelines. |
| R3 - Contexte MCP | Consultation progressive en stdio et HTTP, partage local du catalogue | US-03, US-25, US-26, US-27, US-28, US-37 | Depuis un client MCP, rechercher puis lire un contexte cible sur les deux transports pendant une edition Vue, sans fuite de secrets ni ecrasement. |
| R4 - Analyse SQL | Validation dialectale et plans estimes opt-in, accessibles par Vue/API/MCP | US-29, US-30, US-31, US-32, US-33, US-34 | Valider une requete, refuser une ecriture et une syntaxe non supportee ; obtenir un plan estime autorise pour chaque moteur sans execution metier. |
| R5 - Exploitation durable | Fonctionnement en service natif et sauvegarde/restauration documentes | US-04, US-38 | Redemarrer le service avec le meme catalogue, sauvegarder, restaurer en acces exclusif et verifier le dictionnaire. |
| R6 - Filtres et tri des tableaux | Filtrage et tri accessibles avant pagination dans les tableaux de l'interface | US-45, US-46 | Combiner des filtres, trier un catalogue multipage et conserver les choix d'import. |

## 4. Dependances et travaux transverses

- Ordre fonctionnel : R1 -> R2 -> R3 -> R4 -> R5. Il exprime des portes de recette, pas une obligation de developper tous les composants sequentiellement.
- Dans R1 : US-05 -> US-06/US-07 -> US-08 -> US-10 ; US-11 -> US-12 ; US-13 conditionne l'application a une source ; US-14/US-15 necessitent un catalogue importe.
- Le chemin import hors ligne ne depend pas d'une source connectee ni d'une extraction locale.
- Dans R2 : edition avant export enrichi ; contraintes d'identite et import atomique avant conflits, retraits et renommages.
- Dans R3 : les trois outils de consultation reutilisent le catalogue ; la parite HTTP/stdio reutilise les memes services.
- Dans R4 : la validation SQL et l'autorisation par source precedent toute demande de plan.
- La faisabilite des parseurs SQL et du packaging autonome doit etre etudiee avant le developpement, meme si la recette SQL arrive en R4.
- US-35 et US-36 sont initialement livres en R1 et s'appliquent ensuite a chaque fonctionnalite nouvelle.
- US-37 formalise la recette multi-processus en R3 ; les garanties transactionnelles et de non-ecrasement existent des R1/R2.
- US-04/US-38 terminent l'exploitation en R5 ; le repertoire persistant et la possibilite de demarrer sans navigateur sont prevus des R1.
- Avant R3, ne pas annoncer les outils MCP comme disponibles ; avant R4, ne pas annoncer l'analyse SQL comme disponible.

## 5. Portes de qualite communes

- Les criteres Etant donne / Quand / Alors des stories de l'increment sont satisfaits.
- Les erreurs, annulations et cas hors ligne sont demontres, pas seulement le cas nominal.
- Les invariants des specifications sont preserves dans tous les parcours livres.
- Les limites applicables sont explicites, documentees et verifiees aux bornes.
- Les fonctionnalites non livrees ne sont pas presentees comme operationnelles.
- Les cibles OS/architectures annoncees sont testees sur les executables publies, pas seulement via le serveur de developpement.

## 6. Resultat de la preparation

La carte initiale contient 38 stories. R6 ajoute deux stories ; six stories de domaines restent proposees sans increment affecte. Les fiches detaillees apportent les criteres de recette et les references EF ; la carte apporte l'ordre du parcours et les livraisons.
