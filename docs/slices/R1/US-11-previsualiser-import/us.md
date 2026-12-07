# US-11 - Previsualiser un import hors ligne

Increment : R1 - Schema portable

**Acteur / besoin :** En tant qu'utilisateur, je veux verifier un JSON avant import afin de connaitre les changements sans connexion source.

**Exigences :** EF-04, EF-05.

- **Etant donne** un JSON valide et une source indisponible, **quand** j'ouvre l'apercu d'import, **alors** les ajouts, modifications et conflits sont visibles sans tentative de connexion a la source ni ecriture catalogue.
- **Etant donne** un JSON invalide, trop volumineux, avec doublon, reference incoherente ou version majeure inconnue, **quand** je le propose, **alors** l'import est bloque avec motif et le catalogue reste inchange.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
