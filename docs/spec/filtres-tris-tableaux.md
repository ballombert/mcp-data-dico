# Filtres et tri dans les tableaux

Statut : R6 en revue. Les affectations en masse de domaines et leurs selections restent hors R6.

References : [specifications fonctionnelles](./specifications-fonctionnelles.md), [user stories](./user-stories.md), [story map](./user-story-map.md), [gestion des domaines](./gestion-domaines.md).

## Objectif et perimetre

Permettre a l'utilisateur de retrouver et d'ordonner les lignes des tableaux de l'interface locale, sans masquer les limites des resultats ni modifier les donnees du catalogue. Le filtre et le tri concernent les lignes affichees, pas les tables physiques des bases sources.

La proposition couvre les tableaux de sources, du catalogue, des colonnes et index d'un objet, des operations, des conflits d'annotations, du diff d'import et de la derive technique. Les futurs tableaux de l'interface suivent les memes regles lorsqu'ils presentent une liste de lignes. Les arbres, formulaires, listes hors tableau et outils MCP ne sont pas modifies par cette proposition.

## Champs attendus

Les actions, commandes et contenus structures sans ordre metier evident ne sont pas des colonnes triables. Les champs absents d'un tableau ne sont pas inventes.

| Tableau | Filtres au minimum | Tris au minimum |
|---|---|---|
| Sources | nom ou cle, moteur, etat de connexion | nom, moteur, nombre d'objets, date du dernier import |
| Catalogue | recherche existante, source, schema, type, etat de documentation / retrait / ignore, domaine | nom qualifie, source, type, nombre de colonnes |
| Colonnes d'un objet | nom, type natif, nullabilite, sensibilite | position, nom, type natif |
| Index d'un objet | nom, unicite | nom, unicite |
| Operations | source, etat | debut, source, etat, nombre d'objets |
| Conflits d'annotations | cible, choix de resolution | cible, choix de resolution |
| Diff d'import | objet, nature du changement, type | objet, nature du changement, type |
| Derive technique | objet ou colonne, nature du changement, uniquement les elements annotes | objet, colonne, nature du changement |

Le filtre domaine du catalogue reste compatible avec la [specification des domaines](./gestion-domaines.md) : affectation directe par defaut et descendants uniquement sur demande explicite, lorsque cette fonctionnalite sera livree.

## Regles fonctionnelles

### Filtrer

- Chaque tableau propose ses filtres depuis les en-tetes des colonnes, avec des controles identifies par leur libelle ; les filtres disponibles, leurs valeurs actives et leur perimetre sont visibles. Un menu compact associe a chaque colonne filtre correspondante, et un bouton permet de reinitialiser tous les filtres du tableau sans modifier les donnees. Le catalogue utilise les menus de filtre Vuetify dans une table server-side.
- Les filtres de champs differents se combinent par ET. Si un filtre permet plusieurs valeurs, celles-ci se combinent par OU pour ce champ. La recherche textuelle correspond a une sous-chaine litterale, insensible a la casse ; les caracteres speciaux saisis ne deviennent pas des jokers. La politique de comparaison des accents est documentee et identique sur les pages d'un meme tableau.
- Les filtres existants et leurs regles metier restent disponibles, notamment actifs, non documentes, retires et ignores. Reinitialiser revient a l'etat initial propre a l'ecran, pas necessairement a inclure les objets exclus par defaut.
- Afficher le nombre de lignes correspondant aux filtres et, lorsqu'une pagination existe, la page courante et le nombre total de pages. Distinguer une liste vide, un filtre sans resultat, un chargement et une erreur ; un echec n'est jamais presente comme une liste vide ou un resultat actualise.
- L'action de filtrer ne modifie ni une annotation, ni un choix d'import, ni le perimetre d'un import ou d'une synchronisation. Les compteurs globaux d'un apercu restent identifies comme globaux, distincts des comptes filtres.

### Trier

- Les en-tetes triables indiquent le champ et le sens courant ; ils sont utilisables au clavier et exposes aux technologies d'assistance. Une premiere activation trie par ordre croissant, la suivante par ordre decroissant ; une commande permet de revenir a l'ordre initial.
- Un seul champ de tri utilisateur est actif a la fois. Les egalites sont departagees par une cle stable propre aux lignes, afin de conserver un ordre deterministe a donnees inchangees et d'eviter doublons ou omissions entre pages.
- Les nombres sont tries numeriquement, les dates selon leur instant reel et non leur texte localise, et les libelles selon une comparaison textuelle documentee. Les valeurs absentes sont apres les valeurs renseignees dans les deux sens ; les tris utilisent les valeurs completes, non leur eventuelle presentation tronquee.
- L'ordre initial de chaque tableau existant est conserve tant que l'utilisateur n'a pas choisi de tri. Pour les colonnes d'un objet, cet ordre respecte leur position technique ; reinitialiser le tri le restaure sans modifier cette position.

### Pagination, volumes et actualisation

- Le filtrage et le tri portent sur l'ensemble des lignes du tableau concerne, avant pagination, et non uniquement sur la page courante. Sur les jeux complets deja charges, ils peuvent etre appliques localement ; si les donnees sont paginees ou incompletes, le service fournit le resultat global correspondant.
- Chaque tableau du perimetre dispose d'une pagination permettant de parcourir les lignes filtrees et triees, avec le numero de page et le total de pages.
- Une liste tronquee telle que le diff d'import ne doit pas presenter un filtre ou un tri comme global tant que l'ensemble des lignes n'est pas interrogeable. La troncature et le perimetre sont visibles ; pour satisfaire cette specification, rendre toutes les lignes interrogeables de facon bornee avant d'y activer ces commandes.
- Appliquer ou reinitialiser un filtre, ou changer le tri, revient a la premiere page. Le deplacement entre pages conserve filtres et tri. Apres actualisation des donnees, une page devenue inexistante revient a la derniere page disponible et le total est mis a jour.
- Des requetes successives peuvent se terminer dans le desordre : seule la reponse correspondant aux controles les plus recents est affichee comme resultat courant. Les erreurs sont visibles et ne remplacent pas silencieusement les resultats valides par un succes.
- Les tailles de pages et limites de recherche sont documentees et validees ; aucun chargement illimite du catalogue n'est impose. La coherence entre pages est garantie pour des donnees inchangees ; en cas de modification concurrente, l'interface ne pretend pas fournir un instantane fige si aucun mecanisme ne le garantit.

### Actions sur les lignes et accessibilite

- Le tri ou le filtre ne change pas l'identite d'une ligne, ses liens, ses boutons ou son choix de resolution. Les controles et leurs libelles restent accessibles au clavier, avec un etat de tri et des messages de resultat perceptibles sans dependre uniquement de la couleur.
- Dans les conflits d'import, les choix deja effectues restent rattaches a leur conflit meme lorsque la ligne est masquee ou change de page. Les commandes existantes « Tout conserver » et « Tout remplacer » portent sur tous les conflits de l'apercu, pas seulement sur les lignes filtrees ; ce perimetre doit etre explicitement indique avant application.
- Pour la selection en masse des domaines, une selection est explicite et rattachee aux identites des objets, jamais aux positions des lignes. Changer de page, de filtre ou de tri conserve la selection ; le nombre total selectionne et le nombre masque par les filtres sont visibles. L'utilisateur peut vider la selection ; la confirmation enumere le perimetre reel, conformement a la specification des domaines.
- La reinitialisation des filtres ou du tri n'annule ni les choix de resolution deja effectues ni la selection explicite. Quitter l'ecran met fin a cette selection ; aucune persistance entre sessions n'est promise.

## Criteres de recette

1. Dans chacun des tableaux du perimetre, appliquer les filtres et tris du tableau des champs attendus ; les lignes, valeurs actives et comptes affiches correspondent aux criteres. Reinitialiser revient aux filtres et a l'ordre initiaux, y compris l'ordre technique des colonnes.
2. Sur un catalogue depassant une page, combiner texte, source et type puis trier par nombre de colonnes : chaque page provient de l'ensemble filtre et trie, le total est correct et les lignes de meme valeur restent stables. Un changement de filtre ou de tri ramene a la premiere page.
3. Trier des nombres 2 et 10, des dates et des valeurs absentes dans les deux sens ; verifier l'ordre numerique, chronologique et le placement des valeurs absentes. Une recherche contenant `%` ou `_` les traite comme caracteres litteraux.
4. Filtrer un apercu d'import et consulter un diff tronque : les compteurs globaux restent distincts des resultats filtres, et aucune commande ne pretend couvrir les lignes non interrogeables. La resolution d'un conflit reste associee au bon element apres tri et pagination ; une commande globale annonce son perimetre.
5. Selectionner des objets pour une affectation en masse, masquer une partie par filtre puis changer de page et de tri : le total et le nombre masque restent visibles ; la confirmation concerne les identites effectivement selectionnees, pas toutes les lignes correspondant au filtre.
6. Provoquer une erreur puis des reponses de recherche recues dans un ordre inverse : l'erreur est visible et une ancienne reponse ne remplace pas l'etat le plus recent. Les etats vide, aucun resultat et chargement sont distincts.
7. Utiliser filtres, tri et reinitialisation au clavier et verifier l'annonce du sens de tri ; les actions de chaque ligne restent associees au bon objet.

## Choix retenus et dependances

- Les comparaisons sont insensibles a la casse et sensibles aux accents ; les identites de chaque tableau departagent les egalites. Les dates sont comparees comme instants et les nombres numeriquement.
- Les bornes de recherche et de pagination des apercus et du catalogue sont documentees dans l'[architecture R6](../slices/R6/ARCHITECTURE-R6.md).
- La selection en masse des domaines et ses criteres de recette dependent de [US-42](./user-stories.md#us-42---affecter-des-domaines-en-masse), non incluse dans R6.
