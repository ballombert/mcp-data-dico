<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import { describe } from '../../api/client'
import type { SearchResponse, Source } from '../../api/types'
import { sourcesApi } from '../sources/sourcesApi'
import { catalogApi, type SearchParams } from './catalogApi'
import ExportDictionaryButton from '../export/ExportDictionaryButton.vue'

const route = useRoute()
const q = ref('')
const sourceId = ref(typeof route.query.sourceId === 'string' ? route.query.sourceId : '')
const kind = ref('')
const filter = ref<NonNullable<SearchParams['filter']>>('all')
const domain = ref('')
const page = ref(1)
const pageSize = 25
const sources = ref<Source[]>([])
const result = ref<SearchResponse | null>(null)
const error = ref('')

const pageCount = computed(() => (result.value ? Math.max(1, Math.ceil(result.value.total / result.value.pageSize)) : 1))

async function search(p = 1) {
  error.value = ''
  page.value = p
  try {
    result.value = await catalogApi.search({
      q: q.value.trim() || undefined,
      sourceId: sourceId.value || undefined,
      kind: kind.value || undefined,
      filter: filter.value,
      domain: domain.value.trim() || undefined,
      page: p,
      pageSize,
    })
  } catch (e) {
    error.value = describe(e)
  }
}

onMounted(async () => {
  try {
    sources.value = await sourcesApi.list()
  } catch (e) {
    error.value = describe(e)
  }
  await search()
})
</script>

<template>
  <h1>Catalogue</h1>
  <form @submit.prevent="search(1)">
    <input v-model="q" placeholder="Nom, schema ou commentaire" maxlength="200" aria-label="Recherche" />
    <select v-model="sourceId" aria-label="Source">
      <option value="">Toutes les sources</option>
      <option v-for="s in sources" :key="s.id" :value="s.id">{{ s.displayName }}</option>
    </select>
    <select v-model="kind" aria-label="Type">
      <option value="">Tables et vues</option>
      <option value="table">Tables</option>
      <option value="view">Vues</option>
    </select>
    <select v-model="filter" aria-label="Filtre">
      <option value="all">Actifs</option>
      <option value="undocumented">Non documentes</option>
      <option value="retired">Retires</option>
      <option value="cleared">Descriptions effacees</option>
      <option value="ignored">Ignores</option>
    </select>
    <input v-model="domain" placeholder="Domaine" maxlength="100" aria-label="Domaine" />
    <button type="submit">Rechercher</button>
  </form>
  <ExportDictionaryButton v-if="sourceId" :source-id="sourceId" />
  <p class="error">{{ error }}</p>
  <template v-if="result">
    <p class="total">{{ result.total }} objet(s) - page {{ result.page }} / {{ pageCount }}</p>
    <table v-if="result.items.length">
      <thead><tr><th>Objet</th><th>Source</th><th>Type</th><th>Colonnes</th><th>Commentaire</th></tr></thead>
      <tbody>
        <tr v-for="item in result.items" :key="item.id">
          <td>
            <RouterLink :to="`/catalog/objects/${item.id}`">{{ item.qualifiedName }}</RouterLink>
            <span v-if="item.status === 'retired'" class="badge warn">retire</span>
            <span v-if="item.isIgnored" class="badge warn">ignore</span>
          </td>
          <td>{{ item.sourceName }}</td>
          <td>{{ item.kind }}</td>
          <td>{{ item.columnCount }}</td>
          <td><span class="badge">{{ item.descriptionStatus }}</span> {{ item.summary ?? '' }}</td>
        </tr>
      </tbody>
    </table>
    <p v-else>Aucun objet ne correspond.</p>
    <nav v-if="pageCount > 1">
      <button :disabled="page <= 1" @click="search(page - 1)">Precedent</button>
      <button :disabled="page >= pageCount" @click="search(page + 1)">Suivant</button>
    </nav>
  </template>
</template>
