# Domaines

Un domaine peut etre une racine sans parent. Sa description facultative est limitee a 4 000 caracteres. L'interface affiche les chemins et les descriptions dans un tableau.

## Echange JSON des definitions

`GET /api/domains/export` telecharge un document JSON `formatVersion: "1.0"`. `POST /api/domains/import` accepte ce document avec l'en-tete `X-DataDico-Request: 1`. Il comprend `domains`, une liste de definitions avec `key`, `name`, `description`, `icon`, `color` et `parentKey`. Les cles portables sont des GUID au format `N` minuscule ; `parentKey` vaut `null` pour une racine. Il ne contient pas les affectations aux objets.

Un reimport identique ne cree pas de doublon. Une definition differente pour une meme cle, ou un nom deja utilise sous le meme parent avec une autre cle, est un conflit : l'import est refuse entierement. Les cycles, parents absents et definitions invalides sont egalement refuses. L'echange est limite a 10 000 domaines et 5 Mo ; aucun changement n'est applique si la validation echoue.
