# US-24 - Limiter les retraits au bon perimetre

Increment : R2 - Dictionnaire maintenable

**Acteur / besoin :** En tant qu'analyste, je veux qu'une synchronisation partielle en perimetre preserve le reste afin d'eviter de faux retraits.

**Exigences :** EF-03, EF-09.

- **Etant donne** des objets dans deux schemas et un instantane complet du premier seulement, **quand** je synchronise, **alors** aucun objet du second n'est marque retire.
- **Etant donne** une extraction echouee ou une visibilite insuffisante ne permettant pas de prouver la completude, **quand** le resultat est examine, **alors** aucune absence n'est transformee en retrait automatique.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
