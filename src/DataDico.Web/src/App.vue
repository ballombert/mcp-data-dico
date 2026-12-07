<template>
  <header>
    <strong>Data Dico</strong>
    <nav>
      <RouterLink to="/sources">Sources</RouterLink>
      <RouterLink to="/operations">Operations</RouterLink>
      <RouterLink to="/import">Import</RouterLink>
      <RouterLink to="/catalog">Catalogue</RouterLink>
    </nav>
  </header>
  <main><RouterView /></main>
</template>
