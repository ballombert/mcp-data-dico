# Gestion des domaines metier

Statut : proposition fonctionnelle a valider ; aucune capacite decrite ici n'est supposee deja livree.

References : [specifications fonctionnelles](./specifications-fonctionnelles.md), [user stories](./user-stories.md), [story map](./user-story-map.md), [ADR-0015](../adr/0015-annotations-versionnees-et-plan-import.md).

## Objectif et perimetre

Organiser les tables et vues du catalogue par domaines metier, gerer une hierarchie de domaines, les affecter individuellement ou en masse et fusionner deux domaines sans perdre d'affectations. Les domaines sont des annotations humaines propres au catalogue, communes aux sources ; aucune base source n'est modifiee.

Dans cette proposition, « objet » designe une table ou une vue du catalogue. Un objet peut appartenir directement a zero, un ou plusieurs domaines ; un meme domaine peut etre affecte a des objets de sources differentes. Les objets ignores restent administrables ; les objets retires conservent leurs affectations et les retrouvent s'ils reapparaissent.

## Regles fonctionnelles

### Domaines et arborescence

- Un domaine a une identite stable, un nom obligatoire de 1 a 100 caracteres apres suppression des espaces en debut et fin, une icone, une couleur affichee et au plus un parent. Un domaine sans parent est une racine ; les sous-domaines peuvent eux-memes avoir des sous-domaines.
- Le nom est unique parmi les enfants d'un meme parent et parmi les racines, en comparaison ordinale apres normalisation ci-dessus. Des branches differentes peuvent contenir le meme nom : l'interface affiche alors le chemin complet pour lever l'ambiguite. Un changement de nom ne change ni l'identite ni les affectations.
- L'ecran Domaines affiche l'arborescence repliable, le nom, l'icone, la couleur et les objets directement affectes. Il permet de creer, consulter et modifier un domaine, de le deplacer vers une autre branche ou a la racine, et de le supprimer.
- Le deplacement vers soi-meme ou vers un descendant est refuse, de meme que toute operation creant un cycle ou un doublon de nom dans la destination. L'arborescence reste un arbre de racines, jamais un graphe a parents multiples.
- La suppression exige confirmation et n'est possible que pour un domaine sans sous-domaine ni affectation directe, y compris sur un objet ignore ou retire. Sinon, elle est refusee avec le nombre d'elements bloquants ; aucun sous-domaine ni aucune affectation n'est supprime implicitement.
- L'utilisateur choisit la couleur d'une racine et l'icone de chaque domaine dans les choix proposes par l'interface. La couleur d'un sous-domaine est une nuance derivee automatiquement de celle de son parent direct, distincte de celle-ci. Une modification de couleur ou de parent recalcule les nuances de tous les descendants ; les icones restent inchangees.
- La regle de derivation et les couleurs admissibles sont deterministes, documentees et testees avant implementation, y compris aux bornes ; une couleur qui ne permet pas de produire une nuance distincte est refusee avec une explication. La couleur n'est pas le seul moyen de distinguer les domaines : nom et icone restent visibles.

### Affectations et consultation

- Depuis la fiche d'un objet, l'utilisateur ajoute ou retire un ou plusieurs domaines sans modifier les autres annotations. Une meme affectation directe ne peut exister qu'une fois ; ajouter une affectation existante ou retirer une affectation absente ne change rien.
- Depuis les resultats du catalogue, l'utilisateur selectionne explicitement des objets puis ajoute ou retire un domaine en masse. L'action ajoute ou retire uniquement ce domaine ; elle ne remplace jamais les autres affectations.
- La selection en masse est explicite et affiche le nombre d'objets retenus ; une selection de page ne signifie pas automatiquement tous les resultats du filtre. Les objets selectionnes sont identifies par leur source et leur identite, meme en presence d'homonymes.
- Avant confirmation, l'interface indique l'action, le domaine, le nombre d'objets et le nombre deja dans l'etat souhaite. La confirmation applique le lot entier dans une transaction ; un objet introuvable, une selection perimee, un conflit concurrent ou une erreur bloque tout le lot avec diagnostic. L'annulation avant confirmation ne change rien.
- La fiche et les resultats affichent tous les domaines directement affectes, avec leur chemin si necessaire. Le filtre de domaine selectionne les affectations directes ; une option explicite permet d'inclure les descendants, sans creer d'affectation implicite aux ancetres. Un objet rattache a plusieurs domaines de la branche n'apparait qu'une fois dans les resultats.
- La recherche par nom de domaine examine tous les domaines directement affectes. Un objet sans description mais avec au moins une affectation ne doit pas etre considere comme entierement non documente.

### Fusion de deux domaines

- L'utilisateur choisit explicitement un domaine source et un domaine cible distincts. Un apercu indique leurs chemins, leurs couleurs et icones, le nombre d'affectations directes source, les affectations deja presentes sur la cible et les sous-domaines a deplacer. Une confirmation explicite est requise ; l'annulation ne modifie rien.
- A la confirmation, les affectations directes de la source sont transferees a la cible et dedoublonnees ; les autres affectations des objets sont conservees. Les enfants directs de la source deviennent enfants directs de la cible, avec leurs descendants et affectations ; leurs nuances sont recalculees.
- La cible conserve son identite, son nom, son parent, sa couleur et son icone. La source est supprimee apres transfert. La cible peut etre un ancetre de la source mais ne peut pas etre la source elle-meme ni un de ses descendants.
- Si le deplacement des enfants cree un doublon de nom sous la cible, ou si une autre regle d'arborescence est violee, la fusion est refusee avec les elements en cause ; aucun renommage ni fusion supplementaire n'est devine.
- La fusion est atomique et son apercu est invalide si un domaine, une affectation ou une hierarchie concerne change avant confirmation. Dans ce cas, demander un nouvel apercu ; aucune partie du transfert n'est appliquee.

### Concurrence, migration et portabilite

- Les editions de domaine et d'affectations detectent les modifications concurrentes ; elles ne remplacent pas silencieusement une edition plus recente. Les modifications d'affectations participent a la version d'annotation des objets, ainsi qu'a la verification des apercus d'import concernes, conformement a l'[ADR-0015](../adr/0015-annotations-versionnees-et-plan-import.md).
- Le catalogue existant contient un domaine texte facultatif par objet. La migration conserve chaque valeur non nulle comme domaine racine et chaque affectation correspondante ; une meme valeur ordinale est mutualisee entre les objets, y compris entre sources. Les valeurs vides ou nulles ne produisent aucune affectation. Aucun regroupement insensible a la casse ni par similarite n'est effectue ; un cas non migrable bloque la migration avec diagnostic sans perte.
- Un dictionnaire enrichi ancien contenant un domaine texte reste importable : il est interprete comme une affectation a un domaine racine. Les conflits avec des domaines existants sont visibles dans l'apercu et ne sont jamais resolus par une fusion silencieuse.
- L'export enrichi et son import doivent conserver les domaines directement affectes, leur hierarchie, leurs noms, couleurs, icones et identites portables, sans dependre des identifiants internes SQLite. Pour un export d'une source, inclure les domaines directement utilises par ses objets et leurs ancetres necessaires, sans exporter les affectations d'autres sources. Un aller-retour vers un catalogue vide conserve ces informations ; un reimport identique ne cree pas de doublon.
- Lors d'un import enrichi vers un catalogue existant, les differences de definitions de domaines et d'affectations sont presentees dans l'apercu ; le local est conserve par defaut et un remplacement exige un choix explicite. Les references invalides, cycles, collisions et choix devenus perimes bloquent l'application sans ecriture partielle. L'import technique ne modifie pas les domaines ni les affectations.
- Les resultats de recherche et de contexte MCP exposent tous les domaines directs des objets visibles ; les objets ignores ou retires restent exclus. L'evolution des contrats HTTP, MCP et JSON, y compris la compatibilite des clients existants avec le champ texte `domain` et le choix de version du format portable, doit etre specifiee avant livraison : aucune perte silencieuse des domaines supplementaires n'est acceptable.

## Criteres de recette

1. Creer deux racines et un arbre sur au moins trois niveaux ; renommer et deplacer un sous-domaine conserve son identite et ses affectations. Les cycles et doublons de nom entre freres sont refuses ; le meme nom dans deux branches distinctes reste identifiable par son chemin.
2. Choisir couleur et icone d'une racine puis une icone pour son enfant : l'enfant affiche une nuance distincte du parent. Changer la couleur de la racine ou deplacer une branche recalcule toutes les nuances descendantes, y compris apres rechargement ; les bornes et erreurs de couleur sont verifiees.
3. Affecter deux domaines a une table et un domaine a une vue, retirer l'un des domaines puis recharger : les autres affectations et annotations restent intactes. Le filtre direct et l'option descendants renvoient les bons objets sans doublon.
4. Selectionner plusieurs objets, dont des homonymes de sources differentes, et ajouter puis retirer un domaine en masse : seul le domaine choisi change. Une selection perimee ou un conflit sur un seul objet ne modifie aucun objet ; l'annulation ne change rien.
5. Fusionner une source dans une cible ayant deja une affectation commune : aucune affectation n'est dupliquee, les enfants et leurs descendants sont preserves, et les informations de la cible restent identiques. Une cible descendante, un conflit de noms, un apercu perime et une annulation ne modifient rien.
6. Supprimer un domaine vide apres confirmation ; refuser la suppression d'un domaine ayant un enfant ou une affectation, y compris sur un objet ignore ou retire.
7. Migrer un catalogue contenant domaines texte identiques, distincts par la casse et objets sans domaine : toutes les affectations sont conservees sans rapprochement abusif. Exporter une source puis importer dans un catalogue vide et reimporter : hierarchie, apparence et affectations sont conservees sans doublon ni affectation d'une autre source.
8. Apres synchronisation technique, retrait puis reapparition d'un objet, ses domaines sont conserves. Une edition concurrente ou un conflit d'import enrichi est signale sans ecrasement ; MCP et le catalogue presentent tous les domaines directs, dans les limites et regles de visibilite existantes.

## Points a definir avant implementation

- Version et strategie de compatibilite des contrats JSON, HTTP et MCP ; politique de resolution des identites portables et des conflits de domaines, sans supposer qu'un ancien client peut representer plusieurs domaines.
- Algorithme exact de nuance, palette de couleurs et catalogue d'icones, avec criteres d'accessibilite et comportement aux bornes.
- Limites documentees de profondeur, de taille de selection et de nombre d'affectations, ainsi que diagnostics et controle de concurrence des operations groupees.
- Decoupage technique et migration respectant les ADR existantes ; toute evolution incompatible avec celles-ci exige une decision d'architecture explicite.
