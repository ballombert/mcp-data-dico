# US-07 - Choisir le perimetre d'extraction

Increment : R1 - Schema portable

**Acteur / besoin :** En tant qu'analyste, je veux choisir la base et les schemas afin de ne cataloguer que le perimetre utile.

**Exigences :** EF-03.

- **Etant donne** une source accessible, **quand** je selectionne un perimetre autorise, **alors** ce perimetre est affiche avant lancement puis inscrit dans l'instantane.
- **Etant donne** un schema non accessible, **quand** il est demande explicitement, **alors** l'impossibilite est signalee et le programme ne produit pas un instantane pretendument complet sur ce schema.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
