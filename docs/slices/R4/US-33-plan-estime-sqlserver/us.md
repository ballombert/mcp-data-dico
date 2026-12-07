# US-33 - Lire un plan estime SQL Server

Increment : R4 - Analyse SQL

**Acteur / besoin :** En tant qu'analyste SQL, je veux comprendre le plan prevu par SQL Server afin d'examiner les operateurs et index.

**Exigences :** EF-13.

- **Etant donne** une requete valide, une source activee et les droits requis, **quand** je demande le plan, **alors** le plan XML estime et une lecture des informations disponibles sont fournis sans execution metier.
- **Etant donne** une erreur pendant la collecte du plan, **quand** la connexion est liberee, **alors** aucun etat SHOWPLAN actif n'est reutilise par une autre operation ; l'erreur est explicite.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
