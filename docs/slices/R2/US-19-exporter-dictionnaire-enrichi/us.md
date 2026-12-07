# US-19 - Transporter le dictionnaire enrichi

Increment : R2 - Dictionnaire maintenable

**Acteur / besoin :** En tant que referent metier, je veux exporter mon travail afin de le reutiliser dans un autre catalogue.

**Exigences :** EF-04, EF-07, EF-08.

- **Etant donne** un dictionnaire enrichi, **quand** je l'exporte puis l'importe dans un catalogue vide, **alors** structure, descriptions, domaines, enumerations, indicateurs et relations metier sont conserves.
- **Etant donne** des identifiants internes SQLite differents dans la destination, **quand** l'import termine, **alors** les liens sont reconstruits grace aux identites portables sans fuite de secrets.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
