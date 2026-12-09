<script setup lang="ts">
import { onMounted, reactive, ref, watch } from 'vue'
import { describe } from '../../api/client'
import type { ChangesPage, DiffItem, Preview } from '../../api/types'
import { importApi } from './importApi'
import DriftDetails from '../sync/DriftDetails.vue'
import ImportTableFilter from './ImportTableFilter.vue'

const props = defineProps<{ diff: NonNullable<Preview['diff']>; previewId: string }>()
const labels: Record<string, string> = { added: 'ajouté', modified: 'modifié', retired: 'retiré',
  reactivated: 'réactivé', renamed: 'renommé' }
const changeOptions = Object.entries(labels).map(([value, label]) => ({ value, label }))
const items = ref<DiffItem[]>([])
const page = ref(1)
const pageSize = 25
const total = ref(0)
const busy = ref(false)
const error = ref('')
const filters = reactive({ search: '', change: '', kind: '', sort: '', direction: 'asc' })
let requestSequence = 0

async function load() {
  const sequence = ++requestSequence
  busy.value = true
  error.value = ''
  try {
    const response: ChangesPage = await importApi.changes(props.previewId, page.value, pageSize, filters)
    if (sequence !== requestSequence) return
    items.value = response.items
    total.value = response.total
    if (page.value > Math.max(1, Math.ceil(total.value / pageSize))) {
      page.value = Math.max(1, Math.ceil(total.value / pageSize))
      await load()
    }
  } catch (e) {
    if (sequence === requestSequence) error.value = describe(e)
  } finally {
    if (sequence === requestSequence) busy.value = false
  }
}

function resetPageAndLoad() {
  page.value = 1
  void load()
}

function toggleSort(field: 'object' | 'change' | 'type') {
  if (filters.sort === field) filters.direction = filters.direction === 'asc' ? 'desc' : 'asc'
  else {
    filters.sort = field
    filters.direction = 'asc'
  }
  resetPageAndLoad()
}

function sortState(field: string) {
  return filters.sort !== field ? 'none' : filters.direction === 'asc' ? 'ascending' : 'descending'
}

function resetFilters() {
  filters.search = ''
  filters.change = ''
  filters.kind = ''
  resetPageAndLoad()
}

function resetSort() {
  filters.sort = ''
  filters.direction = 'asc'
  resetPageAndLoad()
}

watch(() => props.previewId, resetPageAndLoad)
watch(() => props.diff, resetPageAndLoad)
onMounted(load)
</script>

<template>
  <section data-test="import-diff-table">
    <p data-test="diff-counts" aria-live="polite">
      Totaux globaux de l'aperçu :
      {{ diff.added }} ajouté(s), {{ diff.modified }} modifié(s), {{ diff.retired }} retiré(s),
      {{ diff.reactivated }} réactivé(s), {{ diff.renamed ?? 0 }} renommé(s), {{ diff.unchanged }} inchangé(s).
    </p>
    <p v-if="diff.truncated" role="status">
      L'aperçu résumé est tronqué à 500 lignes ; le tableau ci-dessous interroge le diff stocké par pages.
    </p>
    <p>
      <button type="button" @click="resetFilters">Réinitialiser les filtres</button>
      <button type="button" @click="resetSort">Réinitialiser le tri</button>
    </p>
    <p v-if="!busy && !error" aria-live="polite">
      {{ total }} ligne(s) correspondant aux filtres.
      <span v-if="total">Page {{ page }} / {{ Math.ceil(total / pageSize) }}</span>
    </p>
    <p v-if="busy" role="status">Chargement du diff…</p>
    <p v-if="error" class="error" role="alert">{{ error }}</p>
    <p v-if="!busy && !error && total === 0 && !filters.search && !filters.change && !filters.kind">
      Aucun changement dans le diff de cet aperçu.
    </p>
    <p v-else-if="!busy && !error && total === 0">Aucun changement ne correspond aux filtres.</p>
    <table>
      <thead>
        <tr>
          <th :aria-sort="sortState('change')"><button type="button" @click="toggleSort('change')">Changement <span v-if="filters.sort === 'change'" aria-hidden="true">{{ filters.direction === 'asc' ? '↑' : '↓' }}</span></button>
            <ImportTableFilter label="Nature du changement" :model-value="filters.change" :options="changeOptions" @apply="filters.change = $event; resetPageAndLoad()" /></th>
          <th :aria-sort="sortState('object')"><button type="button" @click="toggleSort('object')">Objet <span v-if="filters.sort === 'object'" aria-hidden="true">{{ filters.direction === 'asc' ? '↑' : '↓' }}</span></button>
            <ImportTableFilter label="Objet" :model-value="filters.search" @apply="filters.search = $event; resetPageAndLoad()" /></th>
          <th :aria-sort="sortState('type')"><button type="button" @click="toggleSort('type')">Type <span v-if="filters.sort === 'type'" aria-hidden="true">{{ filters.direction === 'asc' ? '↑' : '↓' }}</span></button>
            <ImportTableFilter label="Type" :model-value="filters.kind" @apply="filters.kind = $event; resetPageAndLoad()" /></th>
          <th>Détails</th>
        </tr>
      </thead>
      <tbody v-if="!busy && !error">
        <tr v-for="item in items" :key="JSON.stringify([item.schema, item.name])">
          <td>{{ labels[item.change] ?? item.change }}</td>
          <td>
            <span v-if="item.from">{{ item.from.schema }}.{{ item.from.name }} → </span>{{ item.schema }}.{{ item.name }}
          </td>
          <td>{{ item.kind }}</td>
          <td>
            <span v-if="item.columns">colonnes : {{ item.columns.kept }} conservée(s), {{ item.columns.added }} ajoutée(s),
              {{ item.columns.retired }} retirée(s).</span>
            <div v-for="detail in item.details" :key="detail">{{ detail }}</div>
          </td>
        </tr>
      </tbody>
    </table>
    <nav v-if="!busy && !error" aria-label="Pagination du diff d'import">
      <button :disabled="busy || page === 1" @click="page--; load()">Précédent</button>
      <span>Page {{ page }} / {{ Math.max(1, Math.ceil(total / pageSize)) }}</span>
      <button :disabled="busy || page * pageSize >= total" @click="page++; load()">Suivant</button>
    </nav>
    <DriftDetails v-if="diff.modified" :preview-id="previewId" :revision="diff" />
  </section>
</template>

<style scoped>
table { width: 100%; }
</style>
