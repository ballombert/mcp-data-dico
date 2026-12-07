# US-37 - Partager le catalogue sans perte concurrente

Increment : R3 - Contexte MCP

**Acteur / besoin :** En tant qu'utilisateur, je veux editer dans Vue tout en consultant par MCP afin de ne pas maintenir plusieurs copies divergentes.

**Exigences :** EF-07, EF-15.

- **Etant donne** le service et plusieurs processus stdio sur le meme catalogue, **quand** une annotation est enregistree, **alors** les lectures suivantes la voient apres commit sans etat partiellement applique.
- **Etant donne** deux editions concurrentes ou un verrou durable, **quand** une ecriture ne peut etre appliquee surement, **alors** elle retourne un conflit ou une erreur bornee sans ecraser silencieusement la version recente.
- **Etant donne** deux demarrages avec migration necessaire, **quand** ils ouvrent le catalogue, **alors** la migration est serialisee ou l'une des instances est bloquee explicitement avant utilisation.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
