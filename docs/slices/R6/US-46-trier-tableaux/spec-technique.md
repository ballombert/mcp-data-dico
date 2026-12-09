# US-46 - Tri des tableaux

Statut : en revue. Voir [architecture commune](../ARCHITECTURE-R6.md) et [champs requis](../../../spec/filtres-tris-tableaux.md#champs-attendus).

- Les en-tetes triables sont des boutons ; le sens est visible et annonce par `aria-sort`. Une activation alterne croissant et decroissant, une commande restaure l'ordre initial.
- Sources : nom, moteur, nombre d'objets et date du dernier import ; operations : debut, source, etat et nombre d'objets ; colonnes : position, nom et type ; index : nom et unicite. Pour les dates, comparer les instants ; pour les nombres, comparer numeriquement ; placer les valeurs absentes en dernier dans les deux sens.
- Catalogue : `GET /api/catalog/search` accepte `sort=object|source|kind|columns` et `direction=asc|desc`, facultatifs. Sans tri, l'ordre existant est conserve. Une direction sans tri, un champ ou un sens inconnu retourne `400 validation-failed`. Le tri et son departage par identite precede `Skip` et `Take`.
- Conflits, diff et derive : appliquer les champs de tri requis a l'ensemble interrogeable avant pagination ; la pagination et le tri ne modifient pas les choix d'import. Ne jamais annoncer global un tri sur un apercu tronque.
- Un filtre ou tri remet la pagination a la premiere page ; les controles de page conservent les criteres. Une recherche obsolete ne doit pas ecraser une reponse recente.
