# US-01 - Utiliser un executable autonome

Increment : R1 - Schema portable

**Acteur / besoin :** En tant qu'administrateur local, je veux lancer un executable adapte a mon systeme afin de ne pas installer de runtime applicatif.

**Exigences :** EF-01.

- **Etant donne** une cible OS/architecture annoncee et un poste sans .NET ni Node.js, **quand** je lance l'executable publie, **alors** le programme demarre avec ses dependances et peut ouvrir son catalogue.
- **Etant donne** un repertoire de donnees existant, **quand** je remplace le binaire puis redemarre avec ce repertoire, **alors** mon catalogue et mes annotations restent disponibles ; une incompatibilite de version est signalee avant usage.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
