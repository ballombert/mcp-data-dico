# US-20 - Resoudre un conflit d'annotation

Increment : R2 - Dictionnaire maintenable

**Acteur / besoin :** En tant que referent metier, je veux choisir les annotations a conserver afin de ne pas perdre une correction locale.

**Exigences :** EF-09.

- **Etant donne** une annotation locale differente d'un import enrichi, **quand** j'ouvre l'apercu, **alors** les deux versions sont visibles et le choix par defaut conserve le local.
- **Etant donne** un conflit affiche, **quand** je choisis explicitement le remplacement et confirme, **alors** seule la resolution approuvee est appliquee ; une edition concurrente impose une nouvelle verification.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
