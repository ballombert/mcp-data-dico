# US-30 - Distinguer les limites de validation

Increment : R4 - Analyse SQL

**Acteur / besoin :** En tant que developpeur, je veux savoir quand le programme ne peut pas conclure afin de ne pas confondre silence et validation.

**Exigences :** EF-12.

- **Etant donne** une construction dialectale non supportee, **quand** je l'analyse, **alors** le statut est `unsupported` avec motif, et non `valid`.
- **Etant donne** un catalogue connu comme incomplet/obsolete ou une reference dynamique non resoluble, **quand** les preuves sont insuffisantes, **alors** le statut est `indeterminate` avec les limites expliquees et aucun plan n'est demande.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
