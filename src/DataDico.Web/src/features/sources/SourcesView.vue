<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { describe } from '../../api/client'
import type { ConnectionTest, Source } from '../../api/types'
import ConnectionTestResult from './ConnectionTestResult.vue'
import ScopePicker from './ScopePicker.vue'
import SourceForm from './SourceForm.vue'
import AnnotationEditor from '../catalog/AnnotationEditor.vue'
import ExportDictionaryButton from '../export/ExportDictionaryButton.vue'
import { sourcesApi } from './sourcesApi'
import TableColumnFilterMenu from '../TableColumnFilterMenu.vue'
import { containsText, sortRows, useTableSort } from '../tableSort'
import LocalTablePagination from '../LocalTablePagination.vue'

const sources = ref<Source[]>([])
const error = ref('')
const editing = ref<Source | 'new' | null>(null)
const tests = ref<Record<string, ConnectionTest>>({})
const testing = ref<string | null>(null)
const scopeFor = ref<string | null>(null)
const annotationFor = ref<string | null>(null)
const loading = ref(true)
const loadError = ref(false)
let loadVersion = 0
const nameFilter = ref('')
const engineFilter = ref('')
const connectionFilter = ref('')
type SourceSort = 'name' | 'engine' | 'objects' | 'imported'
const sort = useTableSort<SourceSort>()
const page = ref(1)
const activeFilterCount = computed(() => [
  nameFilter.value.trim(),
  engineFilter.value,
  connectionFilter.value,
].filter(Boolean).length)
const tableSortBy = computed(() => sort.field.value
  ? [{ key: sort.field.value, order: sort.direction.value }]
  : [])
const headers = [
  { title: 'Nom', key: 'name', value: 'displayName', sortable: true, minWidth: '12rem' },
  { title: 'Moteur', key: 'engine', value: 'engine', sortable: true, minWidth: '8rem' },
  { title: 'Connexion', key: 'connection', value: 'connectionStatus', sortable: false, minWidth: '12rem' },
  { title: 'Objets', key: 'objects', value: 'objectCount', sortable: true, align: 'end' as const, minWidth: '7rem' },
  { title: 'Dernier import', key: 'imported', value: 'lastImportedAt', sortable: true, minWidth: '14rem' },
  { title: 'Actions', key: 'actions', sortable: false, minWidth: '22rem' },
]
const visibleSources = computed(() => {
  const rows = sources.value.filter(s =>
    (containsText(s.displayName, nameFilter.value) || containsText(s.key, nameFilter.value))
    && (!engineFilter.value || s.engine === engineFilter.value)
    && (!connectionFilter.value || s.connectionStatus === connectionFilter.value))
  const field = sort.field.value
  if (!field) return rows
  return sortRows(rows, sort.direction.value, s => {
    switch (field) {
      case 'name': return s.displayName
      case 'engine': return s.engine
      case 'objects': return s.objectCount
      case 'imported': return s.lastImportedAt ? Date.parse(s.lastImportedAt) : null
    }
  }, s => s.id)
})
const pageSources = computed(() => visibleSources.value.slice((page.value - 1) * 25, page.value * 25))
watch([nameFilter, engineFilter, connectionFilter, sort.field, sort.direction], () => { page.value = 1 }, { flush: 'sync' })
watch(() => visibleSources.value.length, total => { page.value = Math.min(page.value, Math.max(1, Math.ceil(total / 25))) }, { flush: 'sync' })
function resetFilters() {
  nameFilter.value = ''
  engineFilter.value = ''
  connectionFilter.value = ''
  page.value = 1
}
function resetSort() { sort.reset(); page.value = 1 }
function isSourceSort(value: string): value is SourceSort {
  return value === 'name' || value === 'engine' || value === 'objects' || value === 'imported'
}

function updateTableSort(value: { key: string; order?: boolean | 'asc' | 'desc' }[]) {
  const requested = value.find(item => item.order !== false && isSourceSort(item.key))
  if (!requested || !isSourceSort(requested.key)) {
    sort.reset()
  } else {
    sort.field.value = requested.key
    sort.direction.value = requested.order === 'desc' ? 'desc' : 'asc'
  }
  page.value = 1
}
function applyFilters() { page.value = 1 }

async function load() {
  const version = ++loadVersion
  loading.value = true
  error.value = ''
  loadError.value = false
  try {
    const result = await sourcesApi.list()
    if (version === loadVersion) sources.value = result
  } catch (e) {
    if (version === loadVersion) {
      error.value = describe(e)
      loadError.value = true
    }
  } finally {
    if (version === loadVersion) loading.value = false
  }
}

async function test(s: Source) {
  testing.value = s.id
  try {
    tests.value[s.id] = await sourcesApi.test(s.id)
  } catch (e) {
    error.value = describe(e)
  } finally {
    testing.value = null
  }
}

async function saved() {
  editing.value = null
  await load()
}

onMounted(load)
</script>

<template>
  <h1>Sources</h1>
  <p class="error">{{ error }}</p>
  <button v-if="!editing" class="primary-action" @click="editing = 'new'">Nouvelle source</button>
  <SourceForm v-if="editing" :key="editing === 'new' ? 'new' : editing.id" :source="editing === 'new' ? undefined : editing" @saved="saved" @cancel="editing = null" />
  <div v-if="!loading && !loadError && sources.length" class="sources-table-toolbar">
    <p aria-live="polite">
      {{ visibleSources.length }} source(s) correspondante(s)
      <span class="sources-table-toolbar__active">{{ activeFilterCount }} filtre(s) actif(s)</span>
    </p>
    <div>
      <v-btn :disabled="activeFilterCount === 0" prepend-icon="mdi-filter-off-outline" size="small" variant="text" @click="resetFilters">
        Reinitialiser les filtres
      </v-btn>
      <v-btn :disabled="!sort.field.value" prepend-icon="mdi-sort-off" size="small" variant="text" @click="resetSort">
        Reinitialiser le tri
      </v-btn>
    </div>
  </div>
  <p v-if="loading" role="status">Chargement...</p>
  <p v-if="!loading && !loadError && !sources.length">Aucune source.</p>
  <p v-else-if="!loading && !loadError && !visibleSources.length">Aucune source ne correspond.</p>
  <v-data-table-server
    v-if="!loading && !loadError && sources.length"
    class="data-table sources-table"
    :headers="headers"
    :items="pageSources"
    :items-length="visibleSources.length"
    :items-per-page="25"
    :page="page"
    :sort-by="tableSortBy"
    :mobile="false"
    density="comfortable"
    hide-default-footer
    item-value="id"
    no-data-text="Aucune source ne correspond."
    @update:sort-by="updateTableSort"
  >
    <template #header.name="{ column, isSorted, getSortIcon }">
      <div class="data-table__header">
        <span>{{ column.title }} <v-icon v-if="isSorted(column)" :icon="getSortIcon(column)" aria-hidden="true" size="small" /></span>
        <TableColumnFilterMenu label="Nom ou cle" :active="Boolean(nameFilter)" @apply="applyFilters" @clear="nameFilter = ''">
          <v-text-field
            v-model="nameFilter"
            aria-label="Nom ou cle"
            label="Nom ou cle"
            maxlength="200"
            density="compact"
            variant="outlined"
            hide-details
            @update:model-value="applyFilters"
          />
        </TableColumnFilterMenu>
      </div>
    </template>
    <template #header.engine="{ column, isSorted, getSortIcon }">
      <div class="data-table__header">
        <span>{{ column.title }} <v-icon v-if="isSorted(column)" :icon="getSortIcon(column)" aria-hidden="true" size="small" /></span>
        <TableColumnFilterMenu label="Moteur" :active="Boolean(engineFilter)" @apply="applyFilters" @clear="engineFilter = ''">
          <v-select
            v-model="engineFilter"
            aria-label="Moteur"
            label="Moteur"
            :items="[{ title: 'Tous les moteurs', value: '' }, { title: 'MySQL', value: 'mysql' }, { title: 'SQL Server', value: 'sqlserver' }]"
            item-title="title"
            item-value="value"
            density="compact"
            variant="outlined"
            hide-details
            @update:model-value="applyFilters"
          />
        </TableColumnFilterMenu>
      </div>
    </template>
    <template #header.connection="{ column }">
      <div class="data-table__header">
        <span>{{ column.title }}</span>
        <TableColumnFilterMenu label="Connexion" :active="Boolean(connectionFilter)" @apply="applyFilters" @clear="connectionFilter = ''">
          <v-select
            v-model="connectionFilter"
            aria-label="Connexion"
            label="Connexion"
            :items="[
              { title: 'Tous les états', value: '' },
              { title: 'Configurée', value: 'configured' },
              { title: 'Non configurée', value: 'not-configured' },
            ]"
            item-title="title"
            item-value="value"
            density="compact"
            variant="outlined"
            hide-details
            @update:model-value="applyFilters"
          />
        </TableColumnFilterMenu>
      </div>
    </template>
    <template #header.objects="{ column, isSorted, getSortIcon }">
      <div class="data-table__header">
        <span>{{ column.title }} <v-icon v-if="isSorted(column)" :icon="getSortIcon(column)" aria-hidden="true" size="small" /></span>
      </div>
    </template>
    <template #header.imported="{ column, isSorted, getSortIcon }">
      <div class="data-table__header">
        <span>{{ column.title }} <v-icon v-if="isSorted(column)" :icon="getSortIcon(column)" aria-hidden="true" size="small" /></span>
      </div>
    </template>
    <template #body="{ items }">
      <template v-for="item in items" :key="item.id">
        <tr>
          <td>{{ item.displayName }}<br /><small>{{ item.key }}</small></td>
          <td>{{ item.engine }}</td>
          <td>
            <span class="badge" :class="{ warn: item.connectionStatus !== 'configured' }">{{ item.connectionStatus === 'configured' ? 'configuree' : 'non configuree' }}</span>
            <span v-if="item.connectionStatus === 'configured' && !item.secretAvailable" class="badge warn">secret absent</span>
          </td>
          <td>{{ item.objectCount }}</td>
          <td>{{ item.lastImportedAt ? new Date(item.lastImportedAt).toLocaleString() : '-' }}</td>
          <td>
            <v-btn size="small" variant="text" @click="editing = item">Modifier</v-btn>
            <v-btn size="small" variant="text" @click="annotationFor = annotationFor === item.id ? null : item.id">Description</v-btn>
            <ExportDictionaryButton :source-id="item.id" />
            <template v-if="item.connectionStatus === 'configured'">
              <v-btn :disabled="testing === item.id" size="small" variant="text" @click="test(item)">Tester</v-btn>
              <v-btn size="small" variant="text" @click="scopeFor = scopeFor === item.id ? null : item.id">Extraire...</v-btn>
            </template>
          </td>
        </tr>
        <tr v-if="tests[item.id] || scopeFor === item.id || annotationFor === item.id">
          <td colspan="6">
            <ConnectionTestResult v-if="tests[item.id]" :result="tests[item.id]" />
            <ScopePicker v-if="scopeFor === item.id" :source="item" />
            <AnnotationEditor v-if="annotationFor === item.id" type="source" :id="item.id" @saved="load" />
          </td>
        </tr>
      </template>
      <tr v-if="!items.length"><td colspan="6">Aucune source ne correspond.</td></tr>
    </template>
  </v-data-table-server>
  <LocalTablePagination v-if="!loading && !loadError" v-model="page" :total="visibleSources.length" label="des sources" />
</template>

<style scoped>
.sources-table-toolbar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.75rem 1rem;
  margin-bottom: 0.65rem;
}

.sources-table-toolbar p {
  margin: 0;
  color: var(--color-muted);
  font-size: 0.85rem;
}

.sources-table-toolbar__active {
  margin-left: 0.5rem;
  color: var(--color-ink);
  font-weight: 650;
}

.sources-table-toolbar > div {
  display: flex;
  flex-wrap: wrap;
  gap: 0.4rem;
}

.sources-table-toolbar :deep(.v-btn) {
  margin: 0;
}

.sources-table :deep(.v-data-table__td:last-child) {
  min-width: 20rem;
  white-space: nowrap;
}

@media (max-width: 900px) {
  .sources-table-toolbar {
    align-items: flex-start;
    flex-direction: column;
  }
}
</style>
