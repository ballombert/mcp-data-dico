# US-27 - Obtenir un contexte cible

Increment : R3 - Contexte MCP

**Acteur / besoin :** En tant qu'assistant IA, je veux le detail des seuls objets selectionnes afin de raisonner sur leurs colonnes et jointures.

**Exigences :** EF-08, EF-10.

- **Etant donne** une liste autorisee de noms qualifies, **quand** j'appelle `get_tables_context`, **alors** je recois types, descriptions, valeurs documentees, sensibilite, cles composites et relations valides pour ces seuls objets.
- **Etant donne** un objet inconnu/ignore/retire, une relation orpheline ou une demande trop grande, **quand** je demande le contexte, **alors** les indisponibilites et limites sont explicites, sans contexte invente ni relation invalide presentee comme valide.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
