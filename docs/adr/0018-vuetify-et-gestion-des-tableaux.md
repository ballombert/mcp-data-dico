# ADR-0018 - Vuetify et gestion des tableaux

- Statut : Acceptee
- Date : 2026-12-09
- Remplace : [ADR-0012](./0012-frontend-vue-embarque.md) pour le choix de composants ; ses decisions sur Vue, le build et l'embarquement sont conservees.

## Contexte

Les tableaux du frontend doivent proposer un tri, des filtres par colonne, une pagination et des actions par ligne avec une presentation coherente. Une ligne de controles sous les en-tetes prend trop de place et s'adapte mal aux petits ecrans. Certains tableaux sont pagines par l'API ; d'autres sont charges integralement puis filtres et tries dans le frontend.

ADR-0012 retenait Vue sans bibliotheque de composants. Le projet utilise maintenant Vuetify et ses composants de table.

## Decision

- Vuetify est la bibliotheque de composants standard du frontend Vue 3. Vite continue de produire les ressources embarquees servies par l'hote .NET ; aucun serveur Node.js n'est requis a l'execution.
- Utiliser `v-data-table-server` quand le frontend controle les lignes fournies, le tri, la page ou le total. La source des donnees peut etre distante ou deja chargee integralement ; dans les deux cas, filtrage et tri s'appliquent avant la pagination. Les donnees distantes paginees ne sont jamais chargees integralement pour simuler un tableau local.
- Les colonnes triables utilisent le tri Vuetify et annoncent le sens courant. Un clic sur un controle de filtre ne doit pas declencher le tri de son en-tete.
- Les filtres sont accessibles depuis les en-tetes, par une icone et un menu compact partage (`TableColumnFilterMenu`). Chaque menu expose des controles nommes, l'etat actif et les actions applicables au filtre. Un jeu local deja charge peut appliquer ses changements immediatement ; les filtres d'une recherche paginee distante sont appliques explicitement. Les filtres de champs differents se combinent par ET ; les filtres multi-valeurs d'un meme champ, si presentes, se combinent par OU.
- Aucun filtre n'est invente pour une colonne sans critere metier correspondant. Il n'y a pas de ligne de filtres permanente sous l'en-tete.
- Les tableaux utilisent les styles partages `.data-table`, defilent horizontalement si leur largeur minimale depasse l'ecran et conservent les actions associees a chaque identite de ligne, y compris les lignes detaillees.
- Les jeux complets peuvent employer les aides locales de filtre et de tri ; les egalites sont departagees par une cle stable et les valeurs absentes restent apres les valeurs renseignees dans les deux sens.
- Les tests de composants couvrent les filtres, le tri, la pagination et la conservation des actions. `npm run build` valide le typage Vue et la generation des ressources embarquees.

## Consequences

- Les tableaux du catalogue et des sources utilisent le meme langage visuel, avec filtres dans les en-tetes, et peuvent conserver des strategies de pagination distinctes.
- Les menus de filtre sont reutilisables ; un tableau doit declarer explicitement ses filtres et les relier a ses donnees ou a son endpoint.
- Vuetify et Material Design Icons augmentent le bundle frontend et doivent etre pris en compte lors de l'evaluation de la taille des ressources publiees.
- Cette decision remplace le choix « sans bibliotheque de composants » de l'ADR-0012 ; les decisions sur Vue, TypeScript, Vite, le client HTTP, les tests et l'hebergement embarque restent en vigueur.
