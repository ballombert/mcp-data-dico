# US-26 - Rechercher des objets sans saturer le contexte

Increment : R3 - Contexte MCP

**Acteur / besoin :** En tant qu'assistant IA, je veux rechercher tables et vues afin d'identifier les objets pertinents avant d'en demander le detail.

**Exigences :** EF-10.

- **Etant donne** un mot present dans un nom ou une description, **quand** j'appelle `search_tables`, **alors** je recois des noms qualifies et resumes sans toutes les colonnes, en excluant les objets ignores/retires.
- **Etant donne** plus de resultats que la limite documentee, **quand** je parcours les pages, **alors** la continuation est explicite et aucun resultat n'est silencieusement perdu.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
