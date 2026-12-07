# US-08 - Extraire les metadonnees fideles

Increment : R1 - Schema portable

**Acteur / besoin :** En tant qu'analyste, je veux extraire la structure afin de disposer d'une photographie exploitable sans lire les donnees.

**Exigences :** EF-03.

- **Etant donne** une base MySQL ou SQL Server de test, **quand** l'extraction reussit, **alors** tables/vues, types et dimensions, colonnes ordonnees, nullabilite, valeurs par defaut, calculs/identites, commentaires, PK/UK/FK et index attendus sont presents.
- **Etant donne** des noms cites, des objets homonymes dans des schemas distincts et une FK composite, **quand** je consulte le resultat, **alors** les identites et l'ordre des composants sont conserves, sans lecture de lignes ni ecriture source.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
