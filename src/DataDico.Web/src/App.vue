<template>
  <v-app>
    <a class="skip-link" href="#main-content">Aller au contenu</a>
    <header class="app-header">
      <div class="header-inner">
        <RouterLink class="brand" to="/sources" aria-label="Data Dico, accueil">
          <span class="brand-mark" aria-hidden="true">D</span>
          <span class="brand-copy">
            <strong>Data Dico</strong>
            <small>Dictionnaire de données</small>
          </span>
        </RouterLink>
        <nav class="primary-nav" aria-label="Navigation principale">
          <RouterLink to="/sources">Sources</RouterLink>
          <RouterLink to="/operations">Opérations</RouterLink>
          <RouterLink to="/import">Import</RouterLink>
          <RouterLink to="/catalog">Catalogue</RouterLink>
        </nav>
      </div>
    </header>
    <main id="main-content" class="app-content">
      <RouterView />
    </main>
  </v-app>
</template>
