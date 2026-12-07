# US-31 - Autoriser explicitement les plans

Increment : R4 - Analyse SQL

**Acteur / besoin :** En tant qu'administrateur, je veux activer les plans par source afin de controler les acces supplementaires a la base.

**Exigences :** EF-02, EF-13.

- **Etant donne** une source nouvellement configuree, **quand** une analyse demande un plan, **alors** le plan reste desactive et la raison est retournee, sans empecher la validation locale.
- **Etant donne** une source activee et une requete valide, **quand** l'utilisateur demande explicitement le plan avec connexion et droits disponibles, **alors** la demande peut etre transmise ; sans demande explicite aucune connexion de plan n'est ouverte.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
