# US-09 - Suivre, annuler et comprendre une extraction

Increment : R1 - Schema portable

**Acteur / besoin :** En tant qu'utilisateur, je veux voir l'avancement et pouvoir annuler afin de garder le controle d'une operation longue.

**Exigences :** EF-03, EF-15.

- **Etant donne** une extraction en cours, **quand** j'affiche son suivi puis l'annule avant sa fin, **alors** son etat devient annule et aucun instantane complet ni changement SQLite n'est annonce.
- **Etant donne** une coupure ou un delai depasse pendant l'extraction, **quand** l'operation s'arrete, **alors** l'etape et la cause sont affichees et aucune suppression n'est appliquee au catalogue.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
