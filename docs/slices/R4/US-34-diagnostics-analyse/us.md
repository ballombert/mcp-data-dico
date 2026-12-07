# US-34 - Lire les diagnostics et les absences de plan

Increment : R4 - Analyse SQL

**Acteur / besoin :** En tant que developpeur ou assistant IA, je veux un resultat structure afin de distinguer validation et obtention du plan.

**Exigences :** EF-11, EF-12, EF-13.

- **Etant donne** une validation reussie et un plan impossible pour cause de droits, delai, deconnexion ou volume, **quand** le resultat est affiche, **alors** la validation reste visible et l'etat du plan porte sa cause propre.
- **Etant donne** une analyse accessible via Vue/API et MCP livre, **quand** je consulte ses diagnostics, **alors** les statuts sont coherents et un cout estime n'est jamais presente comme une duree mesuree ; les informations absentes ne sont pas inventees.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
