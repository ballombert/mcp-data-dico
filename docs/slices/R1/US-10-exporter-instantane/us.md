# US-10 - Exporter un instantane technique

Increment : R1 - Schema portable

**Acteur / besoin :** En tant qu'analyste, je veux exporter le schema en JSON afin de le transporter sans acces direct a la base.

**Exigences :** EF-04.

- **Etant donne** une extraction complete, **quand** je telecharge son JSON, **alors** le fichier contient version, source stable, moteur, perimetre et metadonnees references conformement au contrat.
- **Etant donne** un catalogue existant, **quand** j'exporte seulement l'instantane, **alors** SQLite reste inchange et le fichier ne contient ni secret, ni chaine de connexion, ni ligne metier.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
