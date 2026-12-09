# US-45 - Filtres des tableaux

Statut : en revue. Voir [architecture commune](../ARCHITECTURE-R6.md) et [champs requis](../../../spec/filtres-tris-tableaux.md#champs-attendus).

- Sources : nom/cle, moteur, connexion ; operations : source, etat ; fiche objet : nom/type/nullabilite/sensibilite des colonnes et nom/unicite des index. Filtrer les listes completes en memoire, sans modifier l'ordre ou les objets d'origine.
- Catalogue : conserver recherche, source, type, etats et domaine existants ; ajouter `schemaContains` pour un filtre textuel sur le schema et une remise a zero. Le parametre existant `schema` reste exact pour les clients existants. La recherche reste bornee cote serveur et les criteres se combinent avant pagination.
- Conflits, diff et derive : filtrer toutes les lignes interrogeables avant pagination ; conserver la version de l'apercu et les choix par identite. Ne pas traiter les compteurs globaux comme des compteurs filtres.
- Chaque tableau distingue chargement, erreur, absence de lignes et absence de correspondance ; la remise a zero n'affecte ni le tri, ni les choix, ni les donnees. Utiliser des controles etiquetes et conserver les actions sur leurs lignes d'origine.
- Toute selection d'objets pour les futures affectations en masse est hors de cette slice tant que cette fonctionnalite n'est pas livree.
