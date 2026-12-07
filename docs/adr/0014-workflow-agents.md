# ADR-0014 - Workflow orchestrateur / architecte / developpeur / lead dev

- Statut : Acceptee
- Date : 2026-12-07

## Decision

Agents Copilot dans `.github/agents/` :

| Agent | Role | Sortie |
|---|---|---|
| `orchestrator` | Choisit la slice, enchaine les roles, tient l'etat dans `docs/slices/<R>/<US>/README.md` | Slice livree ou blocage explicite |
| `architect` | Analyse la story, les ADR et le code ; redige `spec-technique.md` ; propose un ADR si besoin | Spec technique `Prete` |
| `developer` | Implemente strictement la spec, tests compris ; met a jour le README de slice | Code + tests verts |
| `lead-dev` | Revue de code contre la spec, les ADR et les criteres d'acceptation ; lance les tests | `Approuvee` ou liste de corrections |

Cycle par story : `A specifier` -> `Spec prete` -> `En developpement` -> `En revue` -> (`Corrections` -> `En revue`)* -> `Terminee`. Maximum trois boucles de correction avant escalade a l'utilisateur.

## Consequences

Chaque story laisse une trace : spec technique, README de slice code, statut et rapport de revue.
