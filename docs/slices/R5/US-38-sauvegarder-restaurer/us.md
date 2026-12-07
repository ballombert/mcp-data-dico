# US-38 - Sauvegarder et restaurer le dictionnaire

Increment : R5 - Exploitation durable

**Acteur / besoin :** En tant qu'administrateur, je veux sauvegarder puis restaurer le catalogue afin de recuperer le travail de documentation.

**Exigences :** EF-15.

- **Etant donne** un catalogue utilise, **quand** je lance la sauvegarde documentee, **alors** j'obtiens un instantane coherent incluant les ecritures commises, sans dependre d'une copie brute incomplete du fichier SQLite.
- **Etant donne** une sauvegarde compatible et toutes les autres instances arretees, **quand** je confirme sa restauration en acces exclusif, **alors** objets et annotations sont retrouves ; les secrets externes restent a configurer separement.
- **Etant donne** un fichier invalide ou un catalogue encore utilise par une autre instance, **quand** je tente la restauration, **alors** elle est refusee avant remplacement et le catalogue courant reste intact.

---

Source : [backlog](../../../spec/user-stories.md). Exigences : [specifications fonctionnelles](../../../spec/specifications-fonctionnelles.md).
