# US-18 - Ajouter une relation metier

Increment : R2 - Dictionnaire maintenable

**Acteur / besoin :** En tant qu'analyste, je veux documenter une jointure implicite afin de rendre visibles les relations absentes des FK.

**Exigences :** EF-08.

- **Etant donne** deux objets et leurs colonnes, **quand** j'enregistre une relation avec ses paires ordonnees et son explication, **alors** elle apparait comme relation metier distincte des FK physiques.
- **Etant donne** une paire incomplete ou une colonne appartenant a un autre objet, **quand** je tente l'enregistrement, **alors** la relation est refusee avec indication du champ incoherent.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
