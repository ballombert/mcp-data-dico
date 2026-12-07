# US-02 - Ouvrir l'interface locale

Increment : R1 - Schema portable

**Acteur / besoin :** En tant qu'utilisateur, je veux une interface Vue embarquee afin d'utiliser le produit sans serveur frontend separe.

**Exigences :** EF-01, EF-14.

- **Etant donne** le programme publie, **quand** je lance `serve`, **alors** Vue et l'API sont accessibles a l'adresse locale indiquee sans serveur Node.js.
- **Etant donne** le service actif, **quand** une machine distante tente de se connecter ou qu'une requete utilise un Host/Origin non autorise, **alors** l'acces n'est pas accepte ; les mutations intersites ne sont pas executees.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
