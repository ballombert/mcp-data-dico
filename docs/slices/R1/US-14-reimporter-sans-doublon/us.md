# US-14 - Reimporter sans doublon

Increment : R1 - Schema portable

**Acteur / besoin :** En tant qu'analyste, je veux pouvoir rejouer un import afin de reprendre un workflow sans deteriorer le catalogue.

**Exigences :** EF-05.

- **Etant donne** un instantane deja applique, **quand** je le reimporte sans changement, **alors** le nombre d'objets et de relations reste identique et aucune modification metier n'est creee.
- **Etant donne** des objets homonymes de sources ou schemas differents, **quand** je reimporte l'un des perimetres, **alors** les autres objets restent distincts et inchanges.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
