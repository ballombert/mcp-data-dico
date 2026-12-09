# Architecture technique - R6 Filtres et tri des tableaux

Statut : en revue. Perimetre : [specification fonctionnelle](../../spec/filtres-tris-tableaux.md), US-45 et US-46. Les domaines US-39 a US-44 restent hors de cet increment.

- Les tableaux charges integralement appliquent filtres et tris localement sur des copies ; les identites, choix et actions restent inchanges.
- Les listes paginees appliquent filtres et tri a la source, avant pagination, avec departage stable par identite. Les champs et sens de tri invalides sont refuses et les contrats existants restent compatibles.
- Comparaison textuelle insensible a la casse et sensible aux accents ; valeurs absentes en dernier, nombres et dates compares selon leur type. L'ordre initial de chaque tableau reste le defaut et peut etre restaure.
- Un resultat incomplet ne doit jamais etre presente comme complet. Les apercus d'import gardent leurs versions et leurs resolutions ; les commandes globales conservent leur perimetre global.
- Les etats de chargement, erreur, vide, filtres actifs et sens du tri sont distincts et accessibles ; les reponses obsoletes ne remplacent pas une recherche plus recente.
- Les tests couvrent les tris, les filtres combines, la pagination, les erreurs, les changements d'ordre des reponses et la preservation des actions.
- Catalogue et tableaux locaux : pages de 25 lignes ; le catalogue accepte 100 objets au maximum par appel, avec recherche et filtre textuel de schema limites a 200 caracteres. Apercus : pages de 25 changements, 20 conflits dans l'interface, 500 lignes au maximum par appel ; filtres textuels limites a 200 caracteres. Le resume initial du diff reste limite a 500 changements mais le detail interroge le diff complet.
- Les affectations en masse et leur selection appartiennent aux stories de domaines futures, hors R6 ; les garanties de selection de cette fonctionnalite restent a implementer et verifier avec celles-ci.

La cloture des stories reste soumise a la revue prevue par l'ADR-0014.
