# US-06 - Tester la connexion et les droits

Increment : R1 - Schema portable

**Acteur / besoin :** En tant qu'administrateur, je veux tester la source afin de comprendre si elle permet l'introspection.

**Exigences :** EF-02, EF-03.

- **Etant donne** une configuration valide, **quand** je teste la connexion, **alors** le resultat distingue l'acces au serveur et la capacite d'introspection, sans importer de schema.
- **Etant donne** un mot de passe invalide, un serveur injoignable ou des droits manquants, **quand** le test echoue, **alors** la categorie d'erreur est visible sans divulgation du secret ni affirmation trompeuse de visibilite complete.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
