# US-36 - Diagnostiquer les operations

Increment : R1 - Schema portable

**Acteur / besoin :** En tant qu'utilisateur, je veux des etats et erreurs explicites afin de savoir si une action a reellement abouti.

**Exigences :** EF-15.

- **Etant donne** une operation lancee, **quand** elle progresse puis se termine, **alors** son etat distingue attente, execution, reussite, echec ou annulation, sans afficher un echec comme un succes.
- **Etant donne** un echec, **quand** je consulte son diagnostic, **alors** j'obtiens une etape, une cause exploitable et une correlation, sans secret ni journalisation automatique du texte SQL ou des plans.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
