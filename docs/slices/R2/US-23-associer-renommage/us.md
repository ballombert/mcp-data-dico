# US-23 - Associer un renommage explicitement

Increment : R2 - Dictionnaire maintenable

**Acteur / besoin :** En tant qu'analyste, je veux confirmer un renommage afin de rattacher les annotations au bon objet.

**Exigences :** EF-09.

- **Etant donne** un ancien objet absent et un nouvel objet similaire, **quand** je consulte le diff, **alors** aucun renommage automatique n'est applique.
- **Etant donne** une association manuelle sans collision, **quand** je la confirme, **alors** les annotations et references compatibles sont rattachees sans doublon ; une collision bloque l'operation avec diagnostic.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
