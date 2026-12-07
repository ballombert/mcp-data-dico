# US-32 - Lire un plan estime MySQL

Increment : R4 - Analyse SQL

**Acteur / besoin :** En tant qu'analyste SQL, je veux comprendre le plan prevu par MySQL afin d'examiner les acces aux tables et index.

**Exigences :** EF-13.

- **Etant donne** une requete valide autorisee et une source MySQL activee, **quand** je demande son plan, **alors** un EXPLAIN JSON estime est restitue avec les informations disponibles sur les acces, index et estimations.
- **Etant donne** cette analyse, **quand** les commandes envoyees sont verifiees, **alors** ni `EXPLAIN ANALYZE`, ni execution de la requete metier, ni collecte de lignes n'a eu lieu.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
