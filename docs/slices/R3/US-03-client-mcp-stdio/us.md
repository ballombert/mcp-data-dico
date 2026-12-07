# US-03 - Brancher un client MCP stdio

Increment : R3 - Contexte MCP

**Acteur / besoin :** En tant qu'utilisateur d'un assistant IA, je veux configurer le binaire en stdio afin de consulter mon dictionnaire depuis mon client.

**Exigences :** EF-01, EF-11.

- **Etant donne** une configuration client indiquant le binaire et le catalogue, **quand** le client lance `mcp stdio`, **alors** il negocie MCP et decouvre les outils livres sans demarrer Vue.
- **Etant donne** ce processus actif, **quand** des journaux sont emis puis que le client ferme le transport, **alors** stdout reste exclusivement MCP et le processus se termine proprement.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
