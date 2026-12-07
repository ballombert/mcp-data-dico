# US-22 - Gerer les objets retires et reapparus

Increment : R2 - Dictionnaire maintenable

**Acteur / besoin :** En tant qu'analyste, je veux conserver la memoire d'un objet retire afin de ne pas perdre sa documentation.

**Exigences :** EF-06, EF-08, EF-09.

- **Etant donne** un objet absent d'un instantane complet sur son perimetre, **quand** j'applique la synchronisation, **alors** il est marque retire, ses annotations sont conservees et ses relations invalides sont signalees comme orphelines.
- **Etant donne** un objet retire qui reapparait avec la meme identite, **quand** je synchronise, **alors** il redevient actif avec ses annotations et ses relations sont revalidees avant exposition.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
