# US-28 - Utiliser MCP HTTP avec les memes resultats

Increment : R3 - Contexte MCP

**Acteur / besoin :** En tant qu'utilisateur, je veux brancher un client HTTP local afin d'utiliser le service deja demarre.

**Exigences :** EF-01, EF-11.

- **Etant donne** le service web actif et un client Streamable HTTP, **quand** je configure l'URL locale documentee, **alors** je decouvre et appelle les outils livres.
- **Etant donne** le meme catalogue et les memes parametres, **quand** j'appelle un outil par HTTP puis stdio, **alors** les resultats fonctionnels et categories d'erreur sont equivalents ; fermer le client HTTP n'arrete pas le service.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
