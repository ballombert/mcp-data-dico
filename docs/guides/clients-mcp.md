# Clients MCP

## Transport stdio

Exemple VS Code (`.vscode/mcp.json` ou configuration utilisateur) :

```json
{
  "servers": {
    "datadico": {
      "type": "stdio",
      "command": "/opt/datadico/datadico",
      "args": ["mcp", "stdio", "--data-dir", "/Users/moi/Library/Application Support/DataDico"]
    }
  }
}
```

Sur Windows :

```json
{
  "servers": {
    "datadico": {
      "type": "stdio",
      "command": "C:\\Outils\\DataDico\\datadico.exe",
      "args": ["mcp", "stdio", "--data-dir", "C:\\Users\\moi\\AppData\\Local\\DataDico"]
    }
  }
}
```

`--data-dir` est prioritaire sur `DATADICO_DATA_DIR`, lui-meme prioritaire sur le repertoire utilisateur de l'OS. Pour partager le catalogue avec `serve`, utilisez exactement le meme repertoire.

Exemple par environnement :

```json
{
  "servers": {
    "datadico": {
      "type": "stdio",
      "command": "/opt/datadico/datadico",
      "args": ["mcp", "stdio"],
      "env": { "DATADICO_DATA_DIR": "/srv/datadico" }
    }
  }
}
```

Aucun secret de connexion n'est necessaire : les outils MCP ne consultent que le catalogue local.

## Transport HTTP

Le service `datadico serve` doit etre actif. Par defaut, il expose le serveur MCP a :

```text
http://127.0.0.1:5178/mcp
```

Exemple VS Code (`.vscode/mcp.json` ou configuration utilisateur) :

```json
{
  "servers": {
    "datadico-http": {
      "type": "http",
      "url": "http://127.0.0.1:5178/mcp"
    }
  }
}
```

Pour un port personnalise, demarrez `datadico serve --port 5200`, puis utilisez
`http://127.0.0.1:5200/mcp`. Aucun en-tete ni jeton n'est requis. Utilisez `127.0.0.1`
ou `localhost`, jamais le nom de la machine ni une adresse reseau : l'endpoint est
limite au poste local.

## Parcours du catalogue

Pour parcourir `search_tables`, reutilisez exactement les filtres de la premiere page et passez `nextCursor` dans l'appel suivant. La valeur `limit` peut changer entre deux pages. Arretez uniquement lorsque `hasMore` vaut `false` et que `nextCursor` vaut `null`.

Les curseurs sont lies aux resultats courants du catalogue : un objet ajoute, retire ou ignore pendant un parcours peut apparaitre ou non. Les objets visibles pendant tout le parcours restent renvoyes une seule fois.

## Depannage

- Les journaux sont emis sur `stderr`; `stdout` est reserve aux messages MCP.
- Code `2` : ligne de commande invalide.
- Code `3` : catalogue cree par une version plus recente.
- Code `4` : migration du catalogue verrouillee au-dela du delai.
- La fermeture de l'entree standard ou un signal d'arret termine le processus proprement.
- Sur les systemes reseau NFS ou SMB, preferer un repertoire local : le mode WAL SQLite requiert un verrouillage fiable.
