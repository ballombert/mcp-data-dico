<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import { describe } from '../../api/client'
import type { SearchResponse, Source } from '../../api/types'
import { sourcesApi } from '../sources/sourcesApi'
import { catalogApi, type SearchParams } from './catalogApi'
import ExportDictionaryButton from '../export/ExportDictionaryButton.vue'
import TableColumnFilterMenu from '../TableColumnFilterMenu.vue'
import { domainsApi, type Domain } from '../domains/domainsApi'
import ImportFileButton from '../ImportFileButton.vue'
import ImportView from '../import/ImportView.vue'

const route = useRoute()
const initialSourceId = typeof route.query.sourceId === 'string' ? route.query.sourceId : ''
const q = ref('')
const sourceId = ref(initialSourceId)
const schema = ref('')
const kind = ref('')
const filter = ref<NonNullable<SearchParams['filter']>>('all')
const domain = ref('')
const includeDomainDescendants = ref(false)
const domains = ref<Domain[]>([])
const page = ref(1)
const pageSize = 25
const sources = ref<Source[]>([])
const allDomains = computed(() => {
  const rows: Domain[] = []
  const visit = (domain: Domain) => {
    rows.push(domain)
    domain.children.forEach(visit)
  }
  domains.value.forEach(visit)
  return rows
})
const result = ref<SearchResponse | null>(null)
const error = ref('')
const sourcesError = ref('')
const loading = ref(false)
const dirty = ref(false)
const importFile = ref<File | null>(null)
const importBusy = ref(false)
const sort = ref<SearchParams['sort']>()
const direction = ref<SearchParams['direction']>()
let requestId = 0

const pageCount = computed(() => (result.value ? Math.max(1, Math.ceil(result.value.total / result.value.pageSize)) : 1))
const tableSortBy = computed(() => sort.value ? [{ key: sort.value, order: direction.value ?? 'asc' }] : [])
const tableItems = computed(() => result.value && !dirty.value && !error.value ? result.value.items : [])
const noDataText = computed(() => dirty.value
  ? 'Appliquez les filtres pour actualiser les resultats.'
  : error.value ? '' : 'Aucun objet ne correspond.')
const activeFilterCount = computed(() => [
  q.value.trim(),
  schema.value.trim(),
  sourceId.value,
  kind.value,
  filter.value === 'all' ? '' : filter.value,
  domain.value.trim(),
].filter(Boolean).length)
const headers = [
  { title: 'Objet', key: 'object', value: 'qualifiedName', sortable: true },
  { title: 'Source', key: 'source', value: 'sourceName', sortable: true },
  { title: 'Type', key: 'kind', value: 'kind', sortable: true },
  { title: 'Colonnes', key: 'columns', value: 'columnCount', sortable: true, align: 'end' as const },
  { title: 'Commentaire', key: 'comment', value: 'summary', sortable: false },
]

async function search(p = 1) {
  const currentRequest = ++requestId
  error.value = ''
  dirty.value = false
  loading.value = true
  try {
    const response = await catalogApi.search({
      q: q.value.trim() || undefined,
      sourceId: sourceId.value || undefined,
      schemaContains: schema.value.trim() || undefined,
      kind: kind.value || undefined,
      filter: filter.value,
      domain: domain.value.trim() || undefined,
      includeDomainDescendants: includeDomainDescendants.value || undefined,
      page: p,
      pageSize,
      sort: sort.value,
      direction: direction.value,
    })
    if (currentRequest !== requestId) return
    const lastPage = Math.max(1, Math.ceil(response.total / response.pageSize))
    if (p > lastPage) {
      await search(lastPage)
      return
    }
    page.value = p
    result.value = response
  } catch (e) {
    if (currentRequest === requestId) error.value = describe(e)
  } finally {
    if (currentRequest === requestId) loading.value = false
  }
}

function markDirty() {
  dirty.value = true
  requestId++
  loading.value = false
}

function applyFilters() {
  void search(1)
}

function resetFilters() {
  q.value = ''
  sourceId.value = initialSourceId
  schema.value = ''
  kind.value = ''
  filter.value = 'all'
  domain.value = ''
  includeDomainDescendants.value = false
  void search()
}

function isCatalogSort(value: string): value is NonNullable<SearchParams['sort']> {
  return value === 'object' || value === 'source' || value === 'kind' || value === 'columns'
}

function updateTableOptions(options: {
  page: number
  sortBy: { key: string; order?: boolean | 'asc' | 'desc' }[]
}) {
  const requestedSort = options.sortBy.find(item => item.order !== false && isCatalogSort(item.key))
  const nextSort = requestedSort && isCatalogSort(requestedSort.key) ? requestedSort.key : undefined
  const nextDirection = requestedSort?.order === 'desc' ? 'desc' : 'asc'
  const sortChanged = sort.value !== nextSort
    || (nextSort !== undefined && direction.value !== nextDirection)
  const nextPage = sortChanged ? 1 : options.page
  const pageChanged = page.value !== nextPage

  sort.value = nextSort
  direction.value = nextSort ? nextDirection : undefined
  if (sortChanged || pageChanged) void search(nextPage)
}

function clearObjectFilters() {
  q.value = ''
  schema.value = ''
  domain.value = ''
  includeDomainDescendants.value = false
}

function resetSort() {
  sort.value = undefined
  direction.value = undefined
  void search()
}

async function loadSources() {
  try {
    sources.value = await sourcesApi.list()
    sourcesError.value = ''
  } catch (e) {
    sourcesError.value = describe(e)
  }
}

async function refreshAfterImport() {
  await loadSources()
  await search(1)
}

onMounted(async () => {
  await loadSources()
  try {
    domains.value = await domainsApi.list()
  } catch (e) {
    sourcesError.value = describe(e)
  }
  await search()
})
</script>

<template>
  <h1>Catalogue</h1>
  <ImportFileButton @selected="importFile = $event" />
  <v-dialog
    :model-value="importFile !== null"
    :persistent="importBusy"
    aria-label="Importer dans le catalogue"
    max-width="1100"
    scrollable
    @update:model-value="open => { if (!open && !importBusy) importFile = null }"
  >
    <v-card rounded="lg">
      <v-card-title>Importer dans le catalogue</v-card-title>
      <v-card-text>
        <ImportView v-if="importFile" :initial-file="importFile" @busy="importBusy = $event" @applied="refreshAfterImport" />
      </v-card-text>
      <v-card-actions>
        <v-spacer />
        <v-btn :disabled="importBusy" variant="text" @click="importFile = null">Fermer</v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
  <div class="catalog-table-toolbar">
    <div class="catalog-table-toolbar__summary" aria-live="polite">
      <span class="catalog-table-toolbar__count">{{ activeFilterCount }} filtre(s) actif(s)</span>
      <span v-if="result && !dirty && !loading && !error">
        {{ result.total }} objet(s) - page {{ result.page }} / {{ pageCount }}
      </span>
      <span v-else-if="dirty">Filtres modifies : appliquez-les pour actualiser les resultats.</span>
      <span v-else-if="loading" role="status">Chargement...</span>
    </div>
    <div class="catalog-table-toolbar__actions">
      <v-btn v-if="dirty" class="catalog-table-toolbar__apply" color="primary" prepend-icon="mdi-filter-check" size="small" variant="flat" @click="applyFilters">
        Appliquer
      </v-btn>
      <v-btn :disabled="activeFilterCount === 0" prepend-icon="mdi-filter-off-outline" size="small" variant="text" @click="resetFilters">
        Reinitialiser les filtres
      </v-btn>
      <v-btn :disabled="!sort" prepend-icon="mdi-sort-off" size="small" variant="text" @click="resetSort">
        Reinitialiser le tri
      </v-btn>
    </div>
  </div>
  <p v-if="sourcesError" class="error" role="alert">{{ sourcesError }}</p>
  <p v-if="error" class="error" role="alert">{{ error }}</p>
  <v-data-table-server
    class="data-table catalog-table"
    :headers="headers"
    :items="tableItems"
    :items-length="result?.total ?? 0"
    :items-per-page="pageSize"
    :page="page"
    :sort-by="tableSortBy"
    :loading="loading"
    :loading-text="'Chargement du catalogue...'"
    :no-data-text="noDataText"
    :mobile="false"
    density="comfortable"
    hide-default-footer
    item-value="id"
    @update:options="updateTableOptions"
  >
    <template #header.object="{ column, isSorted, getSortIcon }">
      <div class="data-table__header">
        <span>{{ column.title }}</span>
        <v-icon v-if="isSorted(column)" :icon="getSortIcon(column)" aria-hidden="true" size="small" />
        <TableColumnFilterMenu
          label="Objet"
          :active="Boolean(q.trim() || schema.trim() || domain.trim())"
          @apply="applyFilters"
          @clear="clearObjectFilters"
        >
          <v-text-field
            v-model="q"
            aria-label="Recherche"
            label="Nom ou commentaire"
            maxlength="200"
            density="compact"
            variant="outlined"
            hide-details
            @update:model-value="markDirty"
          />
          <v-text-field
            v-model="schema"
            aria-label="Schema"
            label="Schema"
            maxlength="200"
            density="compact"
            variant="outlined"
            hide-details
            @update:model-value="markDirty"
          />
          <v-select
            v-model="domain"
            :items="allDomains"
            item-title="name"
            item-value="id"
            clearable
            label="Domaine"
            density="compact"
            variant="outlined"
            hide-details
            @update:model-value="markDirty"
          />
          <v-checkbox
            v-model="includeDomainDescendants"
            density="compact"
            hide-details
            label="Inclure les sous-domaines"
            @update:model-value="markDirty"
          />
        </TableColumnFilterMenu>
      </div>
    </template>
    <template #header.source="{ column, isSorted, getSortIcon }">
      <div class="data-table__header">
        <span>{{ column.title }}</span>
        <v-icon v-if="isSorted(column)" :icon="getSortIcon(column)" aria-hidden="true" size="small" />
        <TableColumnFilterMenu label="Source" :active="Boolean(sourceId)" @apply="applyFilters" @clear="sourceId = initialSourceId">
          <v-select
            v-model="sourceId"
            aria-label="Source"
            label="Source"
            :items="[{ title: 'Toutes les sources', value: '' }, ...sources.map(item => ({ title: item.displayName, value: item.id }))]"
            item-title="title"
            item-value="value"
            density="compact"
            variant="outlined"
            hide-details
            @update:model-value="markDirty"
          />
        </TableColumnFilterMenu>
      </div>
    </template>
    <template #header.kind="{ column, isSorted, getSortIcon }">
      <div class="data-table__header">
        <span>{{ column.title }}</span>
        <v-icon v-if="isSorted(column)" :icon="getSortIcon(column)" aria-hidden="true" size="small" />
        <TableColumnFilterMenu label="Type" :active="Boolean(kind)" @apply="applyFilters" @clear="kind = ''">
          <v-select
            v-model="kind"
            aria-label="Type"
            label="Type"
            :items="[{ title: 'Tables et vues', value: '' }, { title: 'Tables', value: 'table' }, { title: 'Vues', value: 'view' }]"
            item-title="title"
            item-value="value"
            density="compact"
            variant="outlined"
            hide-details
            @update:model-value="markDirty"
          />
        </TableColumnFilterMenu>
      </div>
    </template>
    <template #header.comment="{ column }">
      <div class="data-table__header">
        <span>{{ column.title }}</span>
        <TableColumnFilterMenu label="Documentation" :active="filter !== 'all'" @apply="applyFilters" @clear="filter = 'all'">
          <v-select
            v-model="filter"
            aria-label="Filtre"
            label="Etat de documentation"
            :items="[
              { title: 'Actifs', value: 'all' },
              { title: 'Non documentes', value: 'undocumented' },
              { title: 'Retires', value: 'retired' },
              { title: 'Descriptions effacees', value: 'cleared' },
              { title: 'Ignores', value: 'ignored' },
            ]"
            item-title="title"
            item-value="value"
            density="compact"
            variant="outlined"
            hide-details
            @update:model-value="markDirty"
          />
        </TableColumnFilterMenu>
      </div>
    </template>
    <template #item.object="{ item }">
      <RouterLink :to="`/catalog/objects/${item.id}`">{{ item.qualifiedName }}</RouterLink>
      <span v-if="item.status === 'retired'" class="badge warn">retire</span>
      <span v-if="item.isIgnored" class="badge warn">ignore</span>
    </template>
    <template #item.comment="{ item }">
      <span class="badge">{{ item.descriptionStatus }}</span> {{ item.summary ?? '' }}
    </template>
  </v-data-table-server>
  <ExportDictionaryButton v-if="sourceId" :source-id="sourceId" />
  <nav v-if="result && !dirty && !loading && !error" aria-label="Pagination du catalogue">
    <button type="button" :disabled="page <= 1" @click="search(page - 1)">Precedent</button>
    <span>Page {{ page }} / {{ pageCount }}</span>
    <button type="button" :disabled="page >= pageCount" @click="search(page + 1)">Suivant</button>
  </nav>
</template>

<style scoped>
.catalog-table-toolbar,
.catalog-table-toolbar__summary,
.catalog-table-toolbar__actions,
.catalog-table__header {
  display: flex;
  align-items: center;
}

.catalog-table-toolbar {
  justify-content: space-between;
  gap: 0.75rem 1rem;
  margin-bottom: 0.65rem;
}

.catalog-table-toolbar__summary,
.catalog-table-toolbar__actions {
  flex-wrap: wrap;
  gap: 0.4rem 0.75rem;
}

.catalog-table-toolbar__summary {
  color: var(--color-muted);
  font-size: 0.85rem;
}

.catalog-table-toolbar__count {
  color: var(--color-ink);
  font-weight: 650;
}

.catalog-table-toolbar__actions :deep(.v-btn) {
  margin: 0;
}

@media (max-width: 900px) {
  .catalog-table-toolbar {
    align-items: flex-start;
    flex-direction: column;
  }
}

@media (max-width: 560px) {
  .catalog-table-toolbar__actions {
    width: 100%;
  }
}
</style>
