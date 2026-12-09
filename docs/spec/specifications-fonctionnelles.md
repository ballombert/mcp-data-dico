# Specifications fonctionnelles - Data Dico MCP

Statut : proposition a valider avant implementation.

Documents associes : [story map](./user-story-map.md), [user stories](./user-stories.md), [gestion des domaines](./gestion-domaines.md), [filtres et tri des tableaux](./filtres-tris-tableaux.md).

## 1. Finalite

Permettre a un utilisateur de transformer le schema technique de bases MySQL et SQL Server en un dictionnaire documente, portable en JSON, conserve dans SQLite et consultable par un assistant IA via MCP.

Le produit extrait des **metadonnees**, jamais les lignes metier. SQLite est un catalogue : il ne recree pas les tables sources pour y executer leurs requetes.

## 2. Acteurs

| Acteur | Besoin |
|---|---|
| Administrateur local | Configurer les connexions, lancer le programme, proteger les secrets et sauvegarder le catalogue. |
| Analyste / referent metier | Trouver les objets et documenter leur sens, leurs valeurs et leurs relations. |
| Developpeur / analyste SQL | Comprendre les schemas et verifier une requete sans recuperer de donnees metier. |
| Assistant IA via client MCP | Decouvrir progressivement les sources, objets et relations utiles a une demande. |

Ce sont des profils d'usage, pas des roles applicatifs avec habilitations distinctes. La premiere version suppose un poste local de confiance.

## 3. Perimetre

### Inclus

- MySQL et SQL Server ; tables, vues et leurs metadonnees accessibles.
- Extraction, export JSON, import hors ligne et synchronisation.
- Dictionnaire SQLite, enrichissement manuel, suivi des changements.
- Vue embarquee ; API locale ; MCP stdio et Streamable HTTP.
- Validation SQL par dialecte et plans estimes sur activation explicite.
- Executables autonomes par plateforme ; fonctionnement persistant via le gestionnaire de services du systeme.

### Exclus

- Copie des donnees, migration SQL vers SQLite, ecriture dans les bases sources.
- Oracle/PostgreSQL dans le premier perimetre.
- Execution libre de requetes, echantillons de donnees et mesures par plan reel.
- Acces reseau, comptes multiutilisateurs, authentification d'entreprise.
- Installation automatique privilegiee et interpretation de toute extension SQL possible.

## 4. Parcours de reference

1. L'administrateur lance le programme local et ouvre l'interface embarquee.
2. Il declare une source MySQL ou SQL Server et teste sa connexion.
3. Il selectionne une base et un perimetre, puis extrait le schema.
4. Il exporte le JSON ; cette action seule ne modifie pas SQLite.
5. Il importe le JSON, verifie l'apercu et confirme l'application transactionnelle.
6. L'analyste recherche une table, documente ses colonnes et ajoute une relation metier.
7. Il exporte le dictionnaire enrichi pour le transmettre ou le sauvegarder.
8. Un client MCP recherche les objets et demande leur contexte cible.
9. Le developpeur soumet une requete ; il recoit sa validation et, si autorise, un plan estime.
10. Lors d'une nouvelle extraction, l'utilisateur examine les differences sans perdre ses annotations.

Variante hors ligne : les etapes 2 et 3 sont realisees ailleurs ; un JSON disponible suffit pour importer, documenter et consulter le catalogue.

## 5. Exigences fonctionnelles

### EF-01 - Demarrage et modes d'utilisation

- Un executable autonome est fourni pour chaque cible OS/architecture officiellement retenue.
- Le poste d'execution n'a besoin ni de .NET ni de Node.js ; le build de developpement peut en avoir besoin.
- `serve` expose Vue, API et MCP HTTP sur l'interface de bouclage uniquement.
- `mcp stdio` est lance par le client MCP, sans interface web ; stdout est exclusivement protocolaire.
- Les deux modes peuvent viser explicitement le meme repertoire de catalogue.
- Les fichiers persistants sont externes au programme et conserves apres redemarrage ou remplacement du binaire.
- Une documentation explique systemd, Windows Service et launchd sans installer automatiquement le service.

### EF-02 - Sources et connexions

- Creer et modifier une source : identifiant stable, nom d'affichage, description, moteur, serveur, base et reference de secret.
- Tester la connexion sans lancer automatiquement une extraction.
- Distinguer connexion impossible, authentification refusee et droits insuffisants.
- Une source importee sans connexion reste consultable ; son etat de connexion est explicitement non configure.
- Changer le nom d'affichage ou les secrets ne change pas l'identite du dictionnaire.
- Les permissions d'introspection et celles des plans sont presentees separement.

### EF-03 - Extraction du schema

- Choisir le perimetre de base/schema et voir le perimetre effectivement couvert.
- Extraire noms qualifies, tables/vues, colonnes et ordre, types natifs et dimensions, nullabilite, valeurs par defaut, identites/calculs, commentaires natifs, PK/UK/FK et index.
- Preserver l'ordre des composants des contraintes et les relations composites.
- Respecter les identifiants cites et les regles de casse du moteur.
- Aucun prelevement de lignes metier ; aucune ecriture dans la source.
- La progression, l'annulation, les echecs et les delais depasses sont visibles.
- Une operation incomplete ne produit pas un instantane presente comme complet et ne declenche aucune suppression.
- L'application indique les limites de visibilite du compte ; elle ne pretend pas detecter des objets invisibles sans preuve de permission.

### EF-04 - Format d'echange JSON

- Distinguer instantane technique et dictionnaire enrichi.
- Inclure version de format, provenance, date, source stable, moteur et perimetre.
- Les objets portent une identite portable et des references verifiables, independantes des cles internes SQLite.
- Le dictionnaire enrichi conserve descriptions, domaines, enumerations, indicateurs et relations metier.
- Exclure secrets, chaines de connexion et donnees metier.
- Fournir JSON Schema et exemples des deux moteurs.
- Refuser formats incompatibles, doublons, references invalides et depassements de limites avant application.

### EF-05 - Import controle

- Importer un fichier sans joindre la source.
- Pour une source inconnue, demander une creation ou une association explicite ; ne jamais fusionner sur le nom d'affichage seul.
- Afficher un apercu des ajouts, modifications, retraits dans le perimetre et conflits d'annotations.
- Annuler avant confirmation ne change rien au catalogue.
- Appliquer toutes les modifications dans une transaction ; un echec laisse le catalogue inchange.
- Un import identique est sans doublon et sans modification metier.
- Verifier que le catalogue n'a pas change depuis l'apercu ; sinon exiger un apercu actualise.

### EF-06 - Navigation dans le catalogue

- Naviguer par source, base/schema et table/vue.
- Rechercher dans les noms techniques et descriptions, sans charger l'ensemble du catalogue.
- Afficher colonnes, contraintes, index et relations avec noms qualifies.
- Filtrer les objets non documentes ou retires ; distinguer absence de description et description vide supprimee volontairement.
- Un catalogue importe est consultable sans connexion source.

### EF-07 - Enrichissement metier

- Editer descriptions de sources, tables/vues et colonnes, et domaine des objets.
- Documenter les valeurs possibles d'une colonne sous forme de couples valeur/libelle, sans les deviner par lecture des donnees.
- Modifier `IsIgnored` pour un objet et `IsSensitive` pour une colonne.
- Les commentaires natifs sont visibles mais separes des annotations humaines.
- Les modifications sont persistees et visibles dans l'export et MCP apres enregistrement.
- Une mise a jour concurrente ne doit pas ecraser silencieusement une edition plus recente.

### EF-08 - Relations metier

- Definir une relation absente des FK physiques : objets source/cible, paires de colonnes ordonnees et description de jointure.
- Verifier que les colonnes appartiennent aux objets selectionnes et que les paires sont completes.
- Distinguer relation physique et relation metier.
- Une relation devenue orpheline reste visible pour correction mais n'est pas exposee comme relation valide via MCP.

### EF-09 - Synchronisation et conflits

- Reutiliser les regles de validation/import pour une nouvelle extraction.
- Preserver les annotations humaines face aux changements techniques et commentaires natifs.
- Lors d'un import enrichi conflictuel, conserver le local par defaut ; remplacer seulement apres choix explicite.
- Marquer comme retires les objets absents d'un instantane complet, uniquement dans son perimetre.
- Un objet reapparu retrouve ses annotations si son identite est la meme.
- Ne pas deviner un renommage ; autoriser une association explicite, sans collision ni perte d'annotations.
- Les relations impactees sont signalees.

### EF-10 - Decouverte MCP

- `list_datasources` retourne identifiants et descriptions, jamais secrets ou connexions completes.
- `search_tables` retourne tables/vues correspondantes et resumes sans leurs colonnes, avec pagination.
- `get_tables_context` retourne le detail cible : colonnes, types, descriptions, valeurs documentees, sensibilite, contraintes et relations valides.
- Les objets retires ou ignores ne sont pas exposes par ces outils de consultation.
- La limite de nombre d'objets, la taille et la pagination sont explicites ; aucun succes ne dissimule une troncature.
- Un objet inconnu, ignore ou retire donne un diagnostic de non-disponibilite, pas un contexte invente.

### EF-11 - Transports et integration MCP

- Les memes outils de consultation et d'analyse sont disponibles en stdio et Streamable HTTP.
- Les resultats fonctionnels sont equivalents a catalogue et parametres identiques.
- Les erreurs sont structurees et exploitables par le client.
- Fournir les exemples de configuration du binaire stdio et de l'URL MCP HTTP locale.
- La fermeture du client arrete proprement son processus stdio ; le service HTTP a un cycle de vie independant.

### EF-12 - Validation SQL

- `analyze_sql_query` et l'interface analysent une seule instruction de lecture dans le dialecte de la source.
- Verifier syntaxe et references : schemas, tables, colonnes, alias, jointures, CTE et sous-requetes dans le sous-ensemble supporte.
- Refuser ecritures, DDL, procedures, instructions multiples, sorties fichier, verrous explicites, acces hors source et fonctions non autorisees.
- Statuts : `valid` (valide dans le perimetre controle), `invalid` (erreur ou politique violee), `unsupported` (construction non prise en charge), `indeterminate` (preuves insuffisantes).
- Une reference introuvable est une erreur par rapport au catalogue ; si celui-ci est declare obsolete ou incomplet, la conclusion peut etre indeterminee.
- L'absence de diagnostic ne doit jamais etre assimilee a une validation si l'analyse est incomplete.
- La validation hors ligne ne garantit ni permissions en production ni performance ni innocuite universelle de fonctions cote serveur.

### EF-13 - Plans estimes

- Desactives par defaut ; activation explicite par source puis demande explicite lors de l'analyse.
- Necessitent une connexion configuree, des droits adaptes et une requete valide autorisee.
- MySQL : plan estime JSON ; SQL Server : plan estime XML, avec restitution lisible et representation brute bornee.
- Ne jamais demander un plan reel ni executer la requete pour mesurer sa duree.
- Presenter couts, estimations, index et avertissements lorsque le moteur les fournit ; distinguer champ absent et valeur nulle.
- Expliquer l'absence de plan : non demande, desactive, hors ligne, refuse, droits insuffisants, delai ou resultat trop volumineux.
- Une erreur de plan n'efface pas un resultat de validation obtenu ; les deux etats sont distincts.

### EF-14 - Confidentialite et protection locale

- Aucun secret dans SQLite, JSON, arguments CLI, reponses MCP, messages d'erreur ou journaux.
- Secrets fournis par environnement ou fichier local protege ; references non secretes uniquement dans le catalogue.
- Aucune ligne metier collectee ; texte SQL et plans non journalises automatiquement.
- Ecoute locale, validation Host/Origin et protection des mutations contre les requetes intersites.
- Les indicateurs de sensibilite documentent les colonnes ; ils ne constituent pas une politique d'anonymisation de donnees puisque celles-ci ne sont pas lues.
- Les valeurs d'enumeration sont saisies par l'utilisateur : l'interface rappelle de ne pas y placer de donnees personnelles ou secrets.

### EF-15 - Exploitation et persistance

- Etats des operations : en attente, en cours, reussie, echouee, annulee ; un resultat partiel n'est pas une reussite complete.
- Une annulation recue apres commit est signalee comme operation deja appliquee, pas comme annulation reussie.
- Erreurs lisibles, sans secret, avec identifiant de correlation et indication de l'etape.
- Plusieurs lecteurs MCP et les editions web peuvent coexister ; un verrou ne produit pas de perte silencieuse.
- Les migrations sont serialisees ; une version de catalogue incompatible bloque le demarrage avec diagnostic.
- Sauvegarder de facon coherente le catalogue ; restaurer avec confirmation en acces exclusif, apres arret des autres instances.
- Une sauvegarde de catalogue ne contient pas les secrets externes ; leur reconfiguration est expliquee.

### EF-16 - Gestion des domaines metier

- Gerer les domaines et sous-domaines en arborescence, avec couleur et icone ; un sous-domaine porte une nuance de son parent.
- Affecter ou retirer des domaines individuellement ou en masse sur les tables/vues ; un objet peut appartenir a plusieurs domaines.
- Fusionner deux domaines apres apercu et confirmation, sans perte d'affectation ni de sous-domaine.
- Preserver les domaines lors des migrations, synchronisations et echanges enrichis ; signaler les conflits et ne jamais ecraser silencieusement une modification.
- Les regles detaillees, limites a definir et criteres de recette figurent dans la [proposition de gestion des domaines](./gestion-domaines.md).

### EF-17 - Filtres et tri des tableaux

- Filtrer et trier les tableaux de l'interface sur leurs champs pertinents, avec des controles accessibles et un ordre initial restaurable.
- Appliquer les criteres a l'ensemble des lignes interrogeables avant pagination ; signaler explicitement toute troncature et ne pas la presenter comme un resultat complet.
- Conserver l'identite et les actions des lignes, ainsi que les choix d'import et selections explicites, sans modifier les donnees par le seul filtrage ou tri.
- Les regles et criteres de recette figurent dans la [proposition de filtres et tri des tableaux](./filtres-tris-tableaux.md).

## 6. Informations et regles transverses

| Information | Proprietaire fonctionnel | Regle |
|---|---|---|
| Structure technique | Base source / instantane importe | Actualisable par synchronisation complete du perimetre. |
| Commentaire natif | Base source | Conserve separement ; ne remplace pas l'annotation humaine. |
| Annotation humaine | Utilisateur du catalogue | Preservee par defaut lors des imports et changements techniques. |
| Relation metier | Utilisateur du catalogue | Validee sur les objets presents ; peut devenir orpheline. |
| Etat retire | Synchronisation | Ne signifie ni suppression physique source ni effacement des annotations. |
| Secret de connexion | Configuration locale externe | Jamais inclus dans le dictionnaire portable. |
| Plan estime | Moteur source | Resultat ponctuel, pas une mesure de temps reel. |

Invariants :

- Aucune ecriture dans MySQL ou SQL Server.
- Aucune modification du catalogue lors d'un simple export ou apercu.
- Aucune suppression induite par un echec d'extraction ou par un objet hors perimetre.
- Aucune validation SQL incomplete presentee comme une garantie.
- Aucune difference fonctionnelle volontaire entre les transports MCP.

## 7. Ecrans attendus

| Ecran | Actions principales |
|---|---|
| Sources | Declarer, modifier, tester, choisir le perimetre, activer les plans. |
| Extraction et operations | Lancer, suivre, annuler, exporter le JSON, consulter une erreur. |
| Import / synchronisation | Choisir le fichier, associer la source, examiner le diff, resoudre les conflits, appliquer. |
| Catalogue | Rechercher, filtrer, naviguer entre objets et relations. |
| Fiche objet | Lire la structure, documenter, marquer ignore/sensible, gerer les relations. |
| Domaines | Administrer l'arborescence, l'apparence, les affectations et les fusions. |
| Analyse SQL | Choisir la source, saisir une requete, demander validation/plan, lire les diagnostics. |

La sauvegarde/restauration peut etre fournie par une commande documentee ; un ecran d'administration supplementaire n'est pas requis.

## 8. Recette et decisions a clore

La recette suit les scenarios des stories et les invariants ci-dessus. Chaque increment livre un parcours utilisable ; aucune capacite reportee n'est affichee comme disponible.

Decisions techniques a clore avant implementation, sans modifier le besoin :

- Versions MySQL/SQL Server et matrice OS/architectures effectivement supportees.
- Parseurs et sous-ensemble SQL supporte par moteur ; refuser explicitement le reste.
- Valeurs chiffrees des limites : fichiers, pagination, contexte MCP, SQL, plans et delais. Elles seront documentees et testees aux bornes, pas choisies silencieusement dans le code.
- Modalites de publication et de signature eventuelle des executables.

Ces documents ne pretendent pas que ces points ont deja ete prototypes ou testes.
