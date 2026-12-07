# US-12 - Confirmer un import atomique

Increment : R1 - Schema portable

**Acteur / besoin :** En tant qu'utilisateur, je veux appliquer l'apercu en une seule operation afin d'eviter un catalogue partiellement importe.

**Exigences :** EF-05, EF-15.

- **Etant donne** un apercu courant confirme, **quand** l'import se termine, **alors** l'ensemble des modifications approuvees est visible ; en cas d'erreur avant commit, aucune ne l'est.
- **Etant donne** un apercu ouvert, **quand** je l'abandonne ou que le catalogue a change depuis sa generation, **alors** aucune application silencieuse n'a lieu et un nouvel apercu est exige dans le second cas.
- **Etant donne** une demande d'annulation recue apres commit, **quand** son resultat est affiche, **alors** l'operation est indiquee comme deja appliquee, pas comme annulee.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
