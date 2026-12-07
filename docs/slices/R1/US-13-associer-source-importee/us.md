# US-13 - Associer explicitement une source importee

Increment : R1 - Schema portable

**Acteur / besoin :** En tant qu'administrateur, je veux controler l'identite cible d'un import afin de ne pas melanger deux dictionnaires.

**Exigences :** EF-02, EF-05.

- **Etant donne** un JSON dont la source est inconnue, **quand** je prepare l'import, **alors** je dois creer une source ou confirmer une association compatible ; aucun rapprochement sur le libelle seul n'est effectue.
- **Etant donne** une source creee depuis le JSON sans secret local, **quand** l'import reussit, **alors** son catalogue est consultable et son etat de connexion reste non configure.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
