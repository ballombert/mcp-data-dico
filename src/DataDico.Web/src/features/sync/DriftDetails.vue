<script setup lang="ts">
import { onMounted, reactive, ref, watch } from 'vue'
import { describe } from '../../api/client'
import type { DriftChangeRow } from '../../api/types'
import { importApi } from '../import/importApi'
import ImportTableFilter from '../import/ImportTableFilter.vue'

const props = defineProps<{ previewId: string; revision?: object }>()
const rows = ref<DriftChangeRow[]>([])
const page = ref(1)
const pageSize = 25
const total = ref(0)
const busy = ref(false)
const error = ref('')
const filters = reactive({
  object: '', column: '', change: '', annotatedOnly: false, sort: '', direction: 'asc',
})
const codes = [
  'kind-changed', 'comment-changed', 'primary-key-changed',
  'unique-constraint-added', 'unique-constraint-removed', 'unique-constraint-changed',
  'foreign-key-added', 'foreign-key-removed', 'foreign-key-changed',
  'index-added', 'index-removed', 'index-changed',
  'column-added', 'column-retired', 'column-reactivated', 'column-type-changed',
  'column-nullability-changed', 'column-default-changed', 'column-identity-changed',
  'column-computed-changed', 'column-comment-changed', 'column-ordinal-changed',
]
const changeOptions = codes.map(code => ({ value: code, label: code }))
const annotationOptions = [{ value: 'true', label: 'Seulement les éléments annotés' }]
let requestSequence = 0

async function load() {
  const sequence = ++requestSequence
  busy.value = true
  error.value = ''
  try {
    const result = await importApi.driftRows(props.previewId, page.value, pageSize, filters)
    if (sequence !== requestSequence) return
    rows.value = result.items
    total.value = result.total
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

function toggleSort(field: 'object' | 'column' | 'change') {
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
  filters.object = ''
  filters.column = ''
  filters.change = ''
  filters.annotatedOnly = false
  resetPageAndLoad()
}

function resetSort() {
  filters.sort = ''
  filters.direction = 'asc'
  resetPageAndLoad()
}

function value(text?: string | null) {
  return text === null || text === undefined || text === '' ? '—' : text
}

watch(() => props.previewId, resetPageAndLoad)
watch(() => props.revision, resetPageAndLoad)
onMounted(load)
</script>

<template>
  <section data-test="drift-details">
    <h2>Dérive technique</h2>
    <p>
      <button type="button" @click="resetFilters">Réinitialiser les filtres</button>
      <button type="button" @click="resetSort">Réinitialiser le tri</button>
    </p>
    <p v-if="!busy && !error" aria-live="polite">
      {{ total }} changement(s) correspondant aux filtres.
      <span v-if="total">Page {{ page }} / {{ Math.ceil(total / pageSize) }}</span>
    </p>
    <p v-if="busy" role="status">Chargement…</p>
    <p v-if="error" class="error" role="alert">{{ error }}</p>
    <p v-if="!busy && !error && total === 0 && !filters.object && !filters.column && !filters.change && !filters.annotatedOnly">
      Aucun détail de dérive dans cet aperçu.
    </p>
    <p v-else-if="!busy && !error && total === 0">Aucun changement ne correspond aux filtres.</p>
    <table>
      <thead>
        <tr>
          <th :aria-sort="sortState('change')"><button type="button" @click="toggleSort('change')">Changement <span v-if="filters.sort === 'change'" aria-hidden="true">{{ filters.direction === 'asc' ? '↑' : '↓' }}</span></button>
            <ImportTableFilter label="Nature du changement" :model-value="filters.change" :options="changeOptions" @apply="filters.change = $event; resetPageAndLoad()" /></th>
          <th :aria-sort="sortState('object')"><button type="button" @click="toggleSort('object')">Objet <span v-if="filters.sort === 'object'" aria-hidden="true">{{ filters.direction === 'asc' ? '↑' : '↓' }}</span></button>
            <ImportTableFilter label="Objet" :model-value="filters.object" @apply="filters.object = $event; resetPageAndLoad()" /></th>
          <th :aria-sort="sortState('column')"><button type="button" @click="toggleSort('column')">Colonne <span v-if="filters.sort === 'column'" aria-hidden="true">{{ filters.direction === 'asc' ? '↑' : '↓' }}</span></button>
            <ImportTableFilter label="Colonne" :model-value="filters.column" @apply="filters.column = $event; resetPageAndLoad()" /></th>
          <th>Avant</th><th>Après</th><th>Annotation
            <ImportTableFilter label="Annotation" :model-value="filters.annotatedOnly ? 'true' : ''" :options="annotationOptions"
              @apply="filters.annotatedOnly = $event === 'true'; resetPageAndLoad()" /></th>
        </tr>
      </thead>
      <tbody v-if="!busy && !error">
        <tr v-for="row in rows" :key="JSON.stringify([row.schema, row.name, row.change, row.column, row.before, row.after])">
          <td><code>{{ row.change }}</code></td>
          <td>{{ row.schema }}.{{ row.name }}</td>
          <td>{{ row.column ?? '—' }}</td>
          <td>{{ value(row.before) }}</td>
          <td>{{ value(row.after) }}<span v-if="row.truncated"> … (tronqué)</span></td>
          <td><span v-if="row.annotated" class="badge">Annoté</span></td>
        </tr>
      </tbody>
    </table>
    <nav v-if="!busy && !error" aria-label="Pagination de la dérive">
      <button :disabled="page === 1 || busy" @click="page--; load()">Précédent</button>
      <span>Page {{ page }} / {{ Math.max(1, Math.ceil(total / pageSize)) }}</span>
      <button :disabled="page * pageSize >= total || busy" @click="page++; load()">Suivant</button>
    </nav>
  </section>
</template>
