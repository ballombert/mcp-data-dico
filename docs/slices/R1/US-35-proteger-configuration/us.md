# US-35 - Proteger la configuration et les contenus

Increment : R1 - Schema portable

**Acteur / besoin :** En tant qu'administrateur, je veux garder les secrets hors du dictionnaire afin de partager les metadonnees sans divulguer les acces.

**Exigences :** EF-14.

- **Etant donne** un secret configure, **quand** je consulte SQLite, exporte le JSON, declenche une erreur ou appelle MCP apres sa livraison, **alors** aucun de ces supports ne contient le secret ou la chaine de connexion complete.
- **Etant donne** une colonne sensible, **quand** elle est documentee ou analysee, **alors** aucune valeur n'est prelevee dans la source et les enumerations ne proviennent que d'une saisie explicite avec rappel de confidentialite.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
