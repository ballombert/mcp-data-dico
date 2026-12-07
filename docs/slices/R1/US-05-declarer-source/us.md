# US-05 - Declarer une source

Increment : R1 - Schema portable

**Acteur / besoin :** En tant qu'administrateur, je veux configurer une source MySQL ou SQL Server afin d'identifier le schema a documenter.

**Exigences :** EF-02, EF-14.

- **Etant donne** un moteur supporte et une configuration complete avec reference de secret, **quand** j'enregistre la source, **alors** elle recoit une identite stable et son secret n'est pas enregistre dans le catalogue.
- **Etant donne** une source documentee, **quand** je change son libelle ou sa reference de secret, **alors** son identite et ses objets ne sont ni dupliques ni perdus.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
