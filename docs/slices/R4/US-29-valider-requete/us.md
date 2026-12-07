# US-29 - Valider une requete dans son dialecte

Increment : R4 - Analyse SQL

**Acteur / besoin :** En tant que developpeur, je veux verifier une requete contre le catalogue afin de reperer les references invalides sans execution.

**Exigences :** EF-12.

- **Etant donne** une requete de lecture supportee avec alias, jointures, CTE ou sous-requetes et des references presentes, **quand** je l'analyse pour la bonne source, **alors** le resultat explique sa validite dans le perimetre controle.
- **Etant donne** une colonne absente, une ecriture, plusieurs instructions ou une fonction interdite, **quand** je demande l'analyse, **alors** un diagnostic d'invalidite est retourne et aucun plan n'est demande a la source.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
