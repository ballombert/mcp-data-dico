# US-04 - Executer le programme comme service

Increment : R5 - Exploitation durable

**Acteur / besoin :** En tant qu'administrateur, je veux confier le programme au gestionnaire natif afin de le conserver actif sans session de terminal.

**Exigences :** EF-01, EF-15.

- **Etant donne** un systeme supporte et les instructions de son gestionnaire de services, **quand** je configure puis demarre le service avec son repertoire de donnees, **alors** le web et MCP HTTP locaux sont disponibles sans ouverture de navigateur.
- **Etant donne** un dictionnaire modifie, **quand** le service est arrete proprement puis redemarre, **alors** le meme catalogue est retrouve ; le programme n'installe pas de service privilegie sans action explicite de l'administrateur.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
