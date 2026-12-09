# User stories - Data Dico MCP

Statut : backlog fonctionnel propose, a valider avant implementation.

References : [specifications](./specifications-fonctionnelles.md), [story map](./user-story-map.md).

Les stories R1 a R5 sont dans le perimetre initial confirme ; leurs increments indiquent la recette, pas une estimation de charge. Les stories de domaines restent proposees hors increment ; les stories de tableaux forment R6. Les limites mentionnees sont les limites documentees du produit ; leurs valeurs restent a fixer avant implementation.

## R1 - Schema portable

### US-01 - Utiliser un executable autonome

**Acteur / besoin :** En tant qu'administrateur local, je veux lancer un executable adapte a mon systeme afin de ne pas installer de runtime applicatif.

**Exigences :** EF-01.

- **Etant donne** une cible OS/architecture annoncee et un poste sans .NET ni Node.js, **quand** je lance l'executable publie, **alors** le programme demarre avec ses dependances et peut ouvrir son catalogue.
- **Etant donne** un repertoire de donnees existant, **quand** je remplace le binaire puis redemarre avec ce repertoire, **alors** mon catalogue et mes annotations restent disponibles ; une incompatibilite de version est signalee avant usage.

### US-02 - Ouvrir l'interface locale

**Acteur / besoin :** En tant qu'utilisateur, je veux une interface Vue embarquee afin d'utiliser le produit sans serveur frontend separe.

**Exigences :** EF-01, EF-14.

- **Etant donne** le programme publie, **quand** je lance `serve`, **alors** Vue et l'API sont accessibles a l'adresse locale indiquee sans serveur Node.js.
- **Etant donne** le service actif, **quand** une machine distante tente de se connecter ou qu'une requete utilise un Host/Origin non autorise, **alors** l'acces n'est pas accepte ; les mutations intersites ne sont pas executees.

### US-05 - Declarer une source

**Acteur / besoin :** En tant qu'administrateur, je veux configurer une source MySQL ou SQL Server afin d'identifier le schema a documenter.

**Exigences :** EF-02, EF-14.

- **Etant donne** un moteur supporte et une configuration complete avec reference de secret, **quand** j'enregistre la source, **alors** elle recoit une identite stable et son secret n'est pas enregistre dans le catalogue.
- **Etant donne** une source documentee, **quand** je change son libelle ou sa reference de secret, **alors** son identite et ses objets ne sont ni dupliques ni perdus.

### US-06 - Tester la connexion et les droits

**Acteur / besoin :** En tant qu'administrateur, je veux tester la source afin de comprendre si elle permet l'introspection.

**Exigences :** EF-02, EF-03.

- **Etant donne** une configuration valide, **quand** je teste la connexion, **alors** le resultat distingue l'acces au serveur et la capacite d'introspection, sans importer de schema.
- **Etant donne** un mot de passe invalide, un serveur injoignable ou des droits manquants, **quand** le test echoue, **alors** la categorie d'erreur est visible sans divulgation du secret ni affirmation trompeuse de visibilite complete.

### US-07 - Choisir le perimetre d'extraction

**Acteur / besoin :** En tant qu'analyste, je veux choisir la base et les schemas afin de ne cataloguer que le perimetre utile.

**Exigences :** EF-03.

- **Etant donne** une source accessible, **quand** je selectionne un perimetre autorise, **alors** ce perimetre est affiche avant lancement puis inscrit dans l'instantane.
- **Etant donne** un schema non accessible, **quand** il est demande explicitement, **alors** l'impossibilite est signalee et le programme ne produit pas un instantane pretendument complet sur ce schema.

### US-08 - Extraire les metadonnees fideles

**Acteur / besoin :** En tant qu'analyste, je veux extraire la structure afin de disposer d'une photographie exploitable sans lire les donnees.

**Exigences :** EF-03.

- **Etant donne** une base MySQL ou SQL Server de test, **quand** l'extraction reussit, **alors** tables/vues, types et dimensions, colonnes ordonnees, nullabilite, valeurs par defaut, calculs/identites, commentaires, PK/UK/FK et index attendus sont presents.
- **Etant donne** des noms cites, des objets homonymes dans des schemas distincts et une FK composite, **quand** je consulte le resultat, **alors** les identites et l'ordre des composants sont conserves, sans lecture de lignes ni ecriture source.

### US-09 - Suivre, annuler et comprendre une extraction

**Acteur / besoin :** En tant qu'utilisateur, je veux voir l'avancement et pouvoir annuler afin de garder le controle d'une operation longue.

**Exigences :** EF-03, EF-15.

- **Etant donne** une extraction en cours, **quand** j'affiche son suivi puis l'annule avant sa fin, **alors** son etat devient annule et aucun instantane complet ni changement SQLite n'est annonce.
- **Etant donne** une coupure ou un delai depasse pendant l'extraction, **quand** l'operation s'arrete, **alors** l'etape et la cause sont affichees et aucune suppression n'est appliquee au catalogue.

### US-10 - Exporter un instantane technique

**Acteur / besoin :** En tant qu'analyste, je veux exporter le schema en JSON afin de le transporter sans acces direct a la base.

**Exigences :** EF-04.

- **Etant donne** une extraction complete, **quand** je telecharge son JSON, **alors** le fichier contient version, source stable, moteur, perimetre et metadonnees references conformement au contrat.
- **Etant donne** un catalogue existant, **quand** j'exporte seulement l'instantane, **alors** SQLite reste inchange et le fichier ne contient ni secret, ni chaine de connexion, ni ligne metier.

### US-11 - Previsualiser un import hors ligne

**Acteur / besoin :** En tant qu'utilisateur, je veux verifier un JSON avant import afin de connaitre les changements sans connexion source.

**Exigences :** EF-04, EF-05.

- **Etant donne** un JSON valide et une source indisponible, **quand** j'ouvre l'apercu d'import, **alors** les ajouts, modifications et conflits sont visibles sans tentative de connexion a la source ni ecriture catalogue.
- **Etant donne** un JSON invalide, trop volumineux, avec doublon, reference incoherente ou version majeure inconnue, **quand** je le propose, **alors** l'import est bloque avec motif et le catalogue reste inchange.

### US-12 - Confirmer un import atomique

**Acteur / besoin :** En tant qu'utilisateur, je veux appliquer l'apercu en une seule operation afin d'eviter un catalogue partiellement importe.

**Exigences :** EF-05, EF-15.

- **Etant donne** un apercu courant confirme, **quand** l'import se termine, **alors** l'ensemble des modifications approuvees est visible ; en cas d'erreur avant commit, aucune ne l'est.
- **Etant donne** un apercu ouvert, **quand** je l'abandonne ou que le catalogue a change depuis sa generation, **alors** aucune application silencieuse n'a lieu et un nouvel apercu est exige dans le second cas.
- **Etant donne** une demande d'annulation recue apres commit, **quand** son resultat est affiche, **alors** l'operation est indiquee comme deja appliquee, pas comme annulee.

### US-13 - Associer explicitement une source importee

**Acteur / besoin :** En tant qu'administrateur, je veux controler l'identite cible d'un import afin de ne pas melanger deux dictionnaires.

**Exigences :** EF-02, EF-05.

- **Etant donne** un JSON dont la source est inconnue, **quand** je prepare l'import, **alors** je dois creer une source ou confirmer une association compatible ; aucun rapprochement sur le libelle seul n'est effectue.
- **Etant donne** une source creee depuis le JSON sans secret local, **quand** l'import reussit, **alors** son catalogue est consultable et son etat de connexion reste non configure.

### US-14 - Reimporter sans doublon

**Acteur / besoin :** En tant qu'analyste, je veux pouvoir rejouer un import afin de reprendre un workflow sans deteriorer le catalogue.

**Exigences :** EF-05.

- **Etant donne** un instantane deja applique, **quand** je le reimporte sans changement, **alors** le nombre d'objets et de relations reste identique et aucune modification metier n'est creee.
- **Etant donne** des objets homonymes de sources ou schemas differents, **quand** je reimporte l'un des perimetres, **alors** les autres objets restent distincts et inchanges.

### US-15 - Rechercher et lire le catalogue

**Acteur / besoin :** En tant qu'analyste, je veux trouver une table et comprendre sa structure afin de travailler sans acces permanent a la source.

**Exigences :** EF-06.

- **Etant donne** un catalogue importe hors ligne, **quand** je recherche un nom puis ouvre un objet, **alors** sa source, son schema, ses colonnes, contraintes, index et relations sont accessibles.
- **Etant donne** plusieurs objets correspondants, **quand** je navigue dans les resultats et filtre les non documentes, **alors** les noms qualifies evitent les confusions et les resultats sont bornes sans omission silencieuse.

### US-35 - Proteger la configuration et les contenus

**Acteur / besoin :** En tant qu'administrateur, je veux garder les secrets hors du dictionnaire afin de partager les metadonnees sans divulguer les acces.

**Exigences :** EF-14.

- **Etant donne** un secret configure, **quand** je consulte SQLite, exporte le JSON, declenche une erreur ou appelle MCP apres sa livraison, **alors** aucun de ces supports ne contient le secret ou la chaine de connexion complete.
- **Etant donne** une colonne sensible, **quand** elle est documentee ou analysee, **alors** aucune valeur n'est prelevee dans la source et les enumerations ne proviennent que d'une saisie explicite avec rappel de confidentialite.

### US-36 - Diagnostiquer les operations

**Acteur / besoin :** En tant qu'utilisateur, je veux des etats et erreurs explicites afin de savoir si une action a reellement abouti.

**Exigences :** EF-15.

- **Etant donne** une operation lancee, **quand** elle progresse puis se termine, **alors** son etat distingue attente, execution, reussite, echec ou annulation, sans afficher un echec comme un succes.
- **Etant donne** un echec, **quand** je consulte son diagnostic, **alors** j'obtiens une etape, une cause exploitable et une correlation, sans secret ni journalisation automatique du texte SQL ou des plans.

## R2 - Dictionnaire maintenable

### US-16 - Documenter le sens metier

**Acteur / besoin :** En tant que referent metier, je veux decrire sources, objets et colonnes afin d'expliquer leur utilisation.

**Exigences :** EF-06, EF-07.

- **Etant donne** une fiche objet, **quand** j'enregistre une description et un domaine puis recharge la fiche, **alors** ces annotations sont conservees separement des commentaires natifs.
- **Etant donne** une source, une table/vue ou une colonne documentable, **quand** j'edite ou efface explicitement sa description, **alors** le nouvel etat est visible dans la recherche et les filtres sans reutilisation silencieuse d'une ancienne annotation.

### US-17 - Decrire les valeurs et indicateurs

**Acteur / besoin :** En tant que referent metier, je veux expliquer les codes et signaler les objets a ignorer ou sensibles afin de guider les consommateurs.

**Exigences :** EF-07, EF-14.

- **Etant donne** une colonne codee, **quand** je saisis des couples valeur/libelle et marque la colonne sensible, **alors** ces metadonnees sont persistees sans lecture des valeurs sources.
- **Etant donne** un objet marque ignore, **quand** je le consulte dans l'administration, **alors** il reste editable ; apres livraison de MCP, il est exclu des outils de consultation.

### US-18 - Ajouter une relation metier

**Acteur / besoin :** En tant qu'analyste, je veux documenter une jointure implicite afin de rendre visibles les relations absentes des FK.

**Exigences :** EF-08.

- **Etant donne** deux objets et leurs colonnes, **quand** j'enregistre une relation avec ses paires ordonnees et son explication, **alors** elle apparait comme relation metier distincte des FK physiques.
- **Etant donne** une paire incomplete ou une colonne appartenant a un autre objet, **quand** je tente l'enregistrement, **alors** la relation est refusee avec indication du champ incoherent.

### US-19 - Transporter le dictionnaire enrichi

**Acteur / besoin :** En tant que referent metier, je veux exporter mon travail afin de le reutiliser dans un autre catalogue.

**Exigences :** EF-04, EF-07, EF-08.

- **Etant donne** un dictionnaire enrichi, **quand** je l'exporte puis l'importe dans un catalogue vide, **alors** structure, descriptions, domaines, enumerations, indicateurs et relations metier sont conserves.
- **Etant donne** des identifiants internes SQLite differents dans la destination, **quand** l'import termine, **alors** les liens sont reconstruits grace aux identites portables sans fuite de secrets.

### US-20 - Resoudre un conflit d'annotation

**Acteur / besoin :** En tant que referent metier, je veux choisir les annotations a conserver afin de ne pas perdre une correction locale.

**Exigences :** EF-09.

- **Etant donne** une annotation locale differente d'un import enrichi, **quand** j'ouvre l'apercu, **alors** les deux versions sont visibles et le choix par defaut conserve le local.
- **Etant donne** un conflit affiche, **quand** je choisis explicitement le remplacement et confirme, **alors** seule la resolution approuvee est appliquee ; une edition concurrente impose une nouvelle verification.

### US-21 - Examiner la derive du schema

**Acteur / besoin :** En tant qu'analyste, je veux voir les changements techniques afin de mettre a jour mon dictionnaire sans perdre son sens metier.

**Exigences :** EF-09.

- **Etant donne** une nouvelle colonne, un type modifie et un commentaire natif change, **quand** je prepare la synchronisation, **alors** ces differences sont affichees avant toute application.
- **Etant donne** des annotations humaines existantes, **quand** j'applique cette synchronisation, **alors** elles sont conservees et les nouvelles metadonnees techniques sont visibles.

### US-22 - Gerer les objets retires et reapparus

**Acteur / besoin :** En tant qu'analyste, je veux conserver la memoire d'un objet retire afin de ne pas perdre sa documentation.

**Exigences :** EF-06, EF-08, EF-09.

- **Etant donne** un objet absent d'un instantane complet sur son perimetre, **quand** j'applique la synchronisation, **alors** il est marque retire, ses annotations sont conservees et ses relations invalides sont signalees comme orphelines.
- **Etant donne** un objet retire qui reapparait avec la meme identite, **quand** je synchronise, **alors** il redevient actif avec ses annotations et ses relations sont revalidees avant exposition.

### US-23 - Associer un renommage explicitement

**Acteur / besoin :** En tant qu'analyste, je veux confirmer un renommage afin de rattacher les annotations au bon objet.

**Exigences :** EF-09.

- **Etant donne** un ancien objet absent et un nouvel objet similaire, **quand** je consulte le diff, **alors** aucun renommage automatique n'est applique.
- **Etant donne** une association manuelle sans collision, **quand** je la confirme, **alors** les annotations et references compatibles sont rattachees sans doublon ; une collision bloque l'operation avec diagnostic.

### US-24 - Limiter les retraits au bon perimetre

**Acteur / besoin :** En tant qu'analyste, je veux qu'une synchronisation partielle en perimetre preserve le reste afin d'eviter de faux retraits.

**Exigences :** EF-03, EF-09.

- **Etant donne** des objets dans deux schemas et un instantane complet du premier seulement, **quand** je synchronise, **alors** aucun objet du second n'est marque retire.
- **Etant donne** une extraction echouee ou une visibilite insuffisante ne permettant pas de prouver la completude, **quand** le resultat est examine, **alors** aucune absence n'est transformee en retrait automatique.

## R3 - Contexte MCP

### US-03 - Brancher un client MCP stdio

**Acteur / besoin :** En tant qu'utilisateur d'un assistant IA, je veux configurer le binaire en stdio afin de consulter mon dictionnaire depuis mon client.

**Exigences :** EF-01, EF-11.

- **Etant donne** une configuration client indiquant le binaire et le catalogue, **quand** le client lance `mcp stdio`, **alors** il negocie MCP et decouvre les outils livres sans demarrer Vue.
- **Etant donne** ce processus actif, **quand** des journaux sont emis puis que le client ferme le transport, **alors** stdout reste exclusivement MCP et le processus se termine proprement.

### US-25 - Decouvrir les sources par MCP

**Acteur / besoin :** En tant qu'assistant IA, je veux lister les sources afin de choisir le bon dictionnaire.

**Exigences :** EF-10.

- **Etant donne** plusieurs sources importees, **quand** j'appelle `list_datasources`, **alors** je recois leurs identifiants et descriptions sans charger les schemas detailles.
- **Etant donne** une source connectee et une autre hors ligne, **quand** elles sont listees, **alors** leurs catalogues restent decouvrables sans divulgation de secret ni de chaine de connexion.

### US-26 - Rechercher des objets sans saturer le contexte

**Acteur / besoin :** En tant qu'assistant IA, je veux rechercher tables et vues afin d'identifier les objets pertinents avant d'en demander le detail.

**Exigences :** EF-10.

- **Etant donne** un mot present dans un nom ou une description, **quand** j'appelle `search_tables`, **alors** je recois des noms qualifies et resumes sans toutes les colonnes, en excluant les objets ignores/retires.
- **Etant donne** plus de resultats que la limite documentee, **quand** je parcours les pages, **alors** la continuation est explicite et aucun resultat n'est silencieusement perdu.

### US-27 - Obtenir un contexte cible

**Acteur / besoin :** En tant qu'assistant IA, je veux le detail des seuls objets selectionnes afin de raisonner sur leurs colonnes et jointures.

**Exigences :** EF-08, EF-10.

- **Etant donne** une liste autorisee de noms qualifies, **quand** j'appelle `get_tables_context`, **alors** je recois types, descriptions, valeurs documentees, sensibilite, cles composites et relations valides pour ces seuls objets.
- **Etant donne** un objet inconnu/ignore/retire, une relation orpheline ou une demande trop grande, **quand** je demande le contexte, **alors** les indisponibilites et limites sont explicites, sans contexte invente ni relation invalide presentee comme valide.

### US-28 - Utiliser MCP HTTP avec les memes resultats

**Acteur / besoin :** En tant qu'utilisateur, je veux brancher un client HTTP local afin d'utiliser le service deja demarre.

**Exigences :** EF-01, EF-11.

- **Etant donne** le service web actif et un client Streamable HTTP, **quand** je configure l'URL locale documentee, **alors** je decouvre et appelle les outils livres.
- **Etant donne** le meme catalogue et les memes parametres, **quand** j'appelle un outil par HTTP puis stdio, **alors** les resultats fonctionnels et categories d'erreur sont equivalents ; fermer le client HTTP n'arrete pas le service.

### US-37 - Partager le catalogue sans perte concurrente

**Acteur / besoin :** En tant qu'utilisateur, je veux editer dans Vue tout en consultant par MCP afin de ne pas maintenir plusieurs copies divergentes.

**Exigences :** EF-07, EF-15.

- **Etant donne** le service et plusieurs processus stdio sur le meme catalogue, **quand** une annotation est enregistree, **alors** les lectures suivantes la voient apres commit sans etat partiellement applique.
- **Etant donne** deux editions concurrentes ou un verrou durable, **quand** une ecriture ne peut etre appliquee surement, **alors** elle retourne un conflit ou une erreur bornee sans ecraser silencieusement la version recente.
- **Etant donne** deux demarrages avec migration necessaire, **quand** ils ouvrent le catalogue, **alors** la migration est serialisee ou l'une des instances est bloquee explicitement avant utilisation.

## R4 - Analyse SQL

### US-29 - Valider une requete dans son dialecte

**Acteur / besoin :** En tant que developpeur, je veux verifier une requete contre le catalogue afin de reperer les references invalides sans execution.

**Exigences :** EF-12.

- **Etant donne** une requete de lecture supportee avec alias, jointures, CTE ou sous-requetes et des references presentes, **quand** je l'analyse pour la bonne source, **alors** le resultat explique sa validite dans le perimetre controle.
- **Etant donne** une colonne absente, une ecriture, plusieurs instructions ou une fonction interdite, **quand** je demande l'analyse, **alors** un diagnostic d'invalidite est retourne et aucun plan n'est demande a la source.

### US-30 - Distinguer les limites de validation

**Acteur / besoin :** En tant que developpeur, je veux savoir quand le programme ne peut pas conclure afin de ne pas confondre silence et validation.

**Exigences :** EF-12.

- **Etant donne** une construction dialectale non supportee, **quand** je l'analyse, **alors** le statut est `unsupported` avec motif, et non `valid`.
- **Etant donne** un catalogue connu comme incomplet/obsolete ou une reference dynamique non resoluble, **quand** les preuves sont insuffisantes, **alors** le statut est `indeterminate` avec les limites expliquees et aucun plan n'est demande.

### US-31 - Autoriser explicitement les plans

**Acteur / besoin :** En tant qu'administrateur, je veux activer les plans par source afin de controler les acces supplementaires a la base.

**Exigences :** EF-02, EF-13.

- **Etant donne** une source nouvellement configuree, **quand** une analyse demande un plan, **alors** le plan reste desactive et la raison est retournee, sans empecher la validation locale.
- **Etant donne** une source activee et une requete valide, **quand** l'utilisateur demande explicitement le plan avec connexion et droits disponibles, **alors** la demande peut etre transmise ; sans demande explicite aucune connexion de plan n'est ouverte.

### US-32 - Lire un plan estime MySQL

**Acteur / besoin :** En tant qu'analyste SQL, je veux comprendre le plan prevu par MySQL afin d'examiner les acces aux tables et index.

**Exigences :** EF-13.

- **Etant donne** une requete valide autorisee et une source MySQL activee, **quand** je demande son plan, **alors** un EXPLAIN JSON estime est restitue avec les informations disponibles sur les acces, index et estimations.
- **Etant donne** cette analyse, **quand** les commandes envoyees sont verifiees, **alors** ni `EXPLAIN ANALYZE`, ni execution de la requete metier, ni collecte de lignes n'a eu lieu.

### US-33 - Lire un plan estime SQL Server

**Acteur / besoin :** En tant qu'analyste SQL, je veux comprendre le plan prevu par SQL Server afin d'examiner les operateurs et index.

**Exigences :** EF-13.

- **Etant donne** une requete valide, une source activee et les droits requis, **quand** je demande le plan, **alors** le plan XML estime et une lecture des informations disponibles sont fournis sans execution metier.
- **Etant donne** une erreur pendant la collecte du plan, **quand** la connexion est liberee, **alors** aucun etat SHOWPLAN actif n'est reutilise par une autre operation ; l'erreur est explicite.

### US-34 - Lire les diagnostics et les absences de plan

**Acteur / besoin :** En tant que developpeur ou assistant IA, je veux un resultat structure afin de distinguer validation et obtention du plan.

**Exigences :** EF-11, EF-12, EF-13.

- **Etant donne** une validation reussie et un plan impossible pour cause de droits, delai, deconnexion ou volume, **quand** le resultat est affiche, **alors** la validation reste visible et l'etat du plan porte sa cause propre.
- **Etant donne** une analyse accessible via Vue/API et MCP livre, **quand** je consulte ses diagnostics, **alors** les statuts sont coherents et un cout estime n'est jamais presente comme une duree mesuree ; les informations absentes ne sont pas inventees.

## R5 - Exploitation durable

### US-04 - Executer le programme comme service

**Acteur / besoin :** En tant qu'administrateur, je veux confier le programme au gestionnaire natif afin de le conserver actif sans session de terminal.

**Exigences :** EF-01, EF-15.

- **Etant donne** un systeme supporte et les instructions de son gestionnaire de services, **quand** je configure puis demarre le service avec son repertoire de donnees, **alors** le web et MCP HTTP locaux sont disponibles sans ouverture de navigateur.
- **Etant donne** un dictionnaire modifie, **quand** le service est arrete proprement puis redemarre, **alors** le meme catalogue est retrouve ; le programme n'installe pas de service privilegie sans action explicite de l'administrateur.

### US-38 - Sauvegarder et restaurer le dictionnaire

**Acteur / besoin :** En tant qu'administrateur, je veux sauvegarder puis restaurer le catalogue afin de recuperer le travail de documentation.

**Exigences :** EF-15.

- **Etant donne** un catalogue utilise, **quand** je lance la sauvegarde documentee, **alors** j'obtiens un instantane coherent incluant les ecritures commises, sans dependre d'une copie brute incomplete du fichier SQLite.
- **Etant donne** une sauvegarde compatible et toutes les autres instances arretees, **quand** je confirme sa restauration en acces exclusif, **alors** objets et annotations sont retrouves ; les secrets externes restent a configurer separement.
- **Etant donne** un fichier invalide ou un catalogue encore utilise par une autre instance, **quand** je tente la restauration, **alors** elle est refusee avant remplacement et le catalogue courant reste intact.

## Proposition a planifier - Gestion des domaines

Les regles et scenarios detailles sont dans la [specification de gestion des domaines](./gestion-domaines.md). Ces stories ne modifient pas retroactivement le contenu des increments R1 a R5.

### US-39 - Administrer les domaines en arborescence

**Acteur / besoin :** En tant que referent metier, je veux creer, consulter, modifier, deplacer et supprimer les domaines afin d'organiser le catalogue.

**Exigences :** EF-16.

- **Etant donne** des domaines et sous-domaines, **quand** je consulte et modifie l'arborescence, **alors** les chemins affiches suivent les deplacements, les identites sont conservees et les cycles ou doublons entre freres sont refuses.
- **Etant donne** un domaine avec enfants ou affectations, **quand** je demande sa suppression, **alors** elle est refusee avec diagnostic ; un domaine vide peut etre supprime apres confirmation.

### US-40 - Distinguer visuellement les domaines

**Acteur / besoin :** En tant que referent metier, je veux associer couleurs et icones aux domaines afin de reconnaitre leurs branches.

**Exigences :** EF-16.

- **Etant donne** une racine avec couleur et un enfant avec icone, **quand** je consulte l'arbre, **alors** l'enfant affiche une nuance distincte de son parent, son nom et son icone.
- **Etant donne** une branche existante, **quand** je change sa couleur racine ou la deplace, **alors** les nuances des descendants sont recalculees et restent visibles apres rechargement.

### US-41 - Affecter des domaines aux objets

**Acteur / besoin :** En tant qu'analyste, je veux ajouter ou retirer des domaines sur une table ou vue afin de la classer dans plusieurs branches.

**Exigences :** EF-06, EF-07, EF-16.

- **Etant donne** une table ou vue, **quand** je lui affecte plusieurs domaines ou en retire un, **alors** les autres affectations et annotations sont conservees.
- **Etant donne** un domaine avec descendants, **quand** je filtre le catalogue, **alors** je peux choisir les seules affectations directes ou inclure explicitement les descendants, sans doublon.

### US-42 - Affecter des domaines en masse

**Acteur / besoin :** En tant qu'analyste, je veux ajouter ou retirer un domaine sur une selection explicite afin de classer plusieurs objets en une action.

**Exigences :** EF-07, EF-16.

- **Etant donne** une selection d'objets, **quand** je confirme l'ajout ou le retrait d'un domaine, **alors** seul ce domaine change pour toute la selection et les autres affectations restent intactes.
- **Etant donne** une selection perimee ou un conflit sur un objet, **quand** je confirme, **alors** aucun changement du lot n'est applique et le diagnostic est visible.

### US-43 - Fusionner deux domaines

**Acteur / besoin :** En tant que referent metier, je veux fusionner un domaine dans un autre afin de reorganiser le catalogue sans perte.

**Exigences :** EF-07, EF-16.

- **Etant donne** deux domaines distincts, **quand** je confirme l'apercu de fusion, **alors** les affectations sont transferees sans doublon, les enfants sont conserves et la cible garde son identite et son apparence.
- **Etant donne** une cible descendante, une collision de noms ou un apercu perime, **quand** je tente la fusion, **alors** elle est refusee sans changement partiel.

### US-44 - Preserver et partager les domaines

**Acteur / besoin :** En tant que referent metier, je veux conserver mes domaines lors des migrations, synchronisations et exports afin de partager mon dictionnaire sans perdre sa classification.

**Exigences :** EF-04, EF-09, EF-10, EF-16.

- **Etant donne** des annotations avec l'ancien domaine texte, **quand** le catalogue est migre ou un ancien dictionnaire importe, **alors** les affectations sont conservees sans rapprochement silencieux de domaines distincts.
- **Etant donne** un dictionnaire avec plusieurs domaines et sous-domaines, **quand** je l'exporte puis l'importe, **alors** les domaines utilises, leurs ancetres et affectations sont conserves ; les conflits et limites de compatibilite sont explicites.

## R6 - Filtres et tri des tableaux

Les tableaux concernes et les regles detaillees figurent dans la [specification des filtres et tris](./filtres-tris-tableaux.md).

### US-45 - Filtrer les tableaux

**Acteur / besoin :** En tant qu'utilisateur, je veux combiner et reinitialiser les filtres des tableaux afin de retrouver les lignes pertinentes.

**Exigences :** EF-06, EF-17.

- **Etant donne** un tableau comportant plusieurs pages, **quand** j'applique plusieurs filtres, **alors** les resultats et le total portent sur toutes les lignes interrogeables, pas seulement la page affichee.
- **Etant donne** des filtres actifs ou une liste tronquee, **quand** je consulte le tableau, **alors** les criteres et limites sont visibles et les actions ou choix existants ne sont pas modifies par le filtrage.

### US-46 - Trier les tableaux

**Acteur / besoin :** En tant qu'utilisateur, je veux ordonner les lignes selon leurs colonnes pertinentes afin de comparer les informations.

**Exigences :** EF-06, EF-17.

- **Etant donne** une colonne triable, **quand** je choisis un sens, **alors** toutes les lignes filtrees sont triees avant pagination avec un ordre stable et le sens est accessible au clavier.
- **Etant donne** un tableau trie, **quand** je reinitialise le tri, **alors** son ordre initial est restaure sans modifier les donnees ni les actions associees aux lignes.

## Regle de cloture d'une story

Une story est terminee seulement lorsque ses criteres sont verifies sur le produit, ses erreurs sont traitees explicitement, ses informations sont coherentes dans les canaux deja livres et sa documentation directement concernee est mise a jour.

Les scenarios presentes ici sont des criteres de recette, pas des tests deja executes.
