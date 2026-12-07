# US-25 - Decouvrir les sources par MCP

Increment : R3 - Contexte MCP

**Acteur / besoin :** En tant qu'assistant IA, je veux lister les sources afin de choisir le bon dictionnaire.

**Exigences :** EF-10.

- **Etant donne** plusieurs sources importees, **quand** j'appelle `list_datasources`, **alors** je recois leurs identifiants et descriptions sans charger les schemas detailles.
- **Etant donne** une source connectee et une autre hors ligne, **quand** elles sont listees, **alors** leurs catalogues restent decouvrables sans divulgation de secret ni de chaine de connexion.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
