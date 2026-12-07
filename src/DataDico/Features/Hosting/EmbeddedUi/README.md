# Hosting/EmbeddedUi - US-02

Sert l'interface Vue embarquee (`wwwroot` en ressources) avec repli SPA hors `/api`.

- Story : [us.md](../../../../../docs/slices/R1/US-02-interface-locale/us.md)
- Spec technique : [spec-technique.md](../../../../../docs/slices/R1/US-02-interface-locale/spec-technique.md)

## Tests

- [DataDico.Tests/Hosting/EmbeddedUiTests.cs](../../../../../tests/DataDico.Tests/Hosting/EmbeddedUiTests.cs) : index, assets references par l'index, repli SPA, 404 `/api` non reecrit
- `scripts/verify-published.sh` : binaire publie (hote et conteneur linux-x64 sans .NET)

> L'ordre `UseEmbeddedUi()` puis `UseRouting()` dans `AppHost.Build` est requis : sinon la route de repli SPA est selectionnee pour `/assets/*` et les fichiers statiques sont ignores.
