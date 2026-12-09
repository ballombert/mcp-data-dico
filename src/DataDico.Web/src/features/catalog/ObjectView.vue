<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { describe } from '../../api/client'
import type { CatalogObject } from '../../api/types'
import { catalogApi } from './catalogApi'
import AnnotationEditor from './AnnotationEditor.vue'
import ColumnAnnotationDialog from './ColumnAnnotationDialog.vue'
import RelationsPanel from '../relations/RelationsPanel.vue'
import { containsText, sortRows, useTableSort } from '../tableSort'
import TableColumnFilterMenu from '../TableColumnFilterMenu.vue'
import LocalTablePagination from '../LocalTablePagination.vue'

const props = defineProps<{ id: string }>()
const obj = ref<CatalogObject | null>(null)
const error = ref('')
const loading = ref(false)
let loadVersion = 0
const editingColumn = ref<{ id: number; name: string; comment?: string | null } | null>(null)
const columnName = ref('')
const columnType = ref('')
const nullable = ref('')
const sensitive = ref('')
const indexName = ref('')
const indexUnique = ref('')
type ColumnSort = 'ordinal' | 'name' | 'type'
type IndexSort = 'name' | 'unique'
const columnSort = useTableSort<ColumnSort>()
const indexSort = useTableSort<IndexSort>()
const columnPage = ref(1)
const indexPage = ref(1)
const columnHeaders = [
  { title: '#', key: 'ordinal', sortable: true },
  { title: 'Nom', key: 'name', sortable: true },
  { title: 'Type', key: 'type', value: 'nativeType', sortable: true },
  { title: 'Null', key: 'nullable', sortable: false },
  { title: 'Defaut', key: 'default', sortable: false },
  { title: 'Commentaire natif', key: 'comment', sortable: false },
  { title: 'Description métier', key: 'description', sortable: false },
  { title: 'Action', key: 'action', sortable: false },
]
const indexHeaders = [
  { title: 'Nom', key: 'name', sortable: true },
  { title: 'Unique', key: 'unique', sortable: true },
  { title: 'Colonnes', key: 'columns', sortable: false },
  { title: 'Filtre', key: 'filter', sortable: false },
]
const columnSortBy = computed(() => columnSort.field.value
  ? [{ key: columnSort.field.value, order: columnSort.direction.value }] : [])
const indexSortBy = computed(() => indexSort.field.value
  ? [{ key: indexSort.field.value, order: indexSort.direction.value }] : [])
const columnFilterCount = computed(() => [columnName.value.trim(), columnType.value.trim(), nullable.value, sensitive.value].filter(Boolean).length)
const indexFilterCount = computed(() => [indexName.value.trim(), indexUnique.value].filter(Boolean).length)
const visibleColumns = computed(() => {
  const rows = (obj.value?.columns ?? []).filter(c =>
    containsText(c.name, columnName.value) && containsText(c.nativeType, columnType.value)
    && (!nullable.value || String(c.isNullable) === nullable.value)
    && (!sensitive.value || String(c.annotation.isSensitive) === sensitive.value))
  const field = columnSort.field.value
  if (!field) return rows
  return sortRows(rows, columnSort.direction.value,
    c => field === 'ordinal' ? c.ordinal : field === 'name' ? c.name : c.nativeType, c => c.id)
})
const visibleIndexes = computed(() => {
  const rows = (obj.value?.indexes ?? []).filter(ix =>
    containsText(ix.name, indexName.value) && (!indexUnique.value || String(ix.isUnique) === indexUnique.value))
  const field = indexSort.field.value
  if (!field) return rows
  return sortRows(rows, indexSort.direction.value, ix => field === 'name' ? ix.name : ix.isUnique, ix => ix.name)
})
const pageColumns = computed(() => visibleColumns.value.slice((columnPage.value - 1) * 25, columnPage.value * 25))
const pageIndexes = computed(() => visibleIndexes.value.slice((indexPage.value - 1) * 25, indexPage.value * 25))
watch([columnName, columnType, nullable, sensitive, columnSort.field, columnSort.direction], () => { columnPage.value = 1 }, { flush: 'sync' })
watch([indexName, indexUnique, indexSort.field, indexSort.direction], () => { indexPage.value = 1 }, { flush: 'sync' })
watch(() => visibleColumns.value.length, total => { columnPage.value = Math.min(columnPage.value, Math.max(1, Math.ceil(total / 25))) }, { flush: 'sync' })
watch(() => visibleIndexes.value.length, total => { indexPage.value = Math.min(indexPage.value, Math.max(1, Math.ceil(total / 25))) }, { flush: 'sync' })
function resetColumnFilters() { columnName.value = ''; columnType.value = ''; nullable.value = ''; sensitive.value = ''; columnPage.value = 1 }
function resetIndexFilters() { indexName.value = ''; indexUnique.value = ''; indexPage.value = 1 }
function resetColumnSort() { columnSort.reset(); columnPage.value = 1 }
function resetIndexSort() { indexSort.reset(); indexPage.value = 1 }
function updateColumnSort(items: { key: string; order?: boolean | 'asc' | 'desc' }[]) {
  const item = items.find(i => i.order !== false && (i.key === 'ordinal' || i.key === 'name' || i.key === 'type'))
  if (!item || (item.key !== 'ordinal' && item.key !== 'name' && item.key !== 'type')) columnSort.reset()
  else {
    columnSort.field.value = item.key
    columnSort.direction.value = item.order === 'desc' ? 'desc' : 'asc'
  }
  columnPage.value = 1
}
function updateIndexSort(items: { key: string; order?: boolean | 'asc' | 'desc' }[]) {
  const item = items.find(i => i.order !== false && (i.key === 'name' || i.key === 'unique'))
  if (!item || (item.key !== 'name' && item.key !== 'unique')) indexSort.reset()
  else {
    indexSort.field.value = item.key
    indexSort.direction.value = item.order === 'desc' ? 'desc' : 'asc'
  }
  indexPage.value = 1
}

async function load(id = props.id) {
  const version = ++loadVersion
  loading.value = true
  error.value = ''
  try {
    const result = await catalogApi.object(id)
    if (version === loadVersion) obj.value = result
  } catch (e) {
    if (version === loadVersion) error.value = describe(e)
  } finally {
    if (version === loadVersion) loading.value = false
  }
}

watch(
  () => props.id,
  (id) => {
    obj.value = null
    void load(id)
  },
  { immediate: true },
)

const cols = (c: string[]) => c.join(', ')
</script>

<template>
  <p><RouterLink to="/catalog">&larr; Catalogue</RouterLink></p>
  <p class="error">{{ error }}</p>
  <p v-if="loading">Chargement...</p>
  <template v-else-if="obj && !error">
    <h1>{{ obj.qualifiedName }} <span class="badge">{{ obj.kind }}</span>
      <span v-if="obj.status === 'retired'" class="badge warn">retire</span></h1>
    <p v-if="obj.status === 'retired'" class="warn" data-test="retired-banner">
      Objet retire le {{ obj.retiredAt ? new Date(obj.retiredAt).toLocaleDateString() : '' }},
      documentation conservee.
    </p>
    <p>Source : {{ obj.sourceName }}</p>
    <p v-if="obj.comment"><em>Commentaire natif :</em> {{ obj.comment }}</p>
    <span v-if="obj.annotation.isIgnored" class="badge warn">Ignore</span>
    <AnnotationEditor type="object" :id="obj.id" :native-comment="obj.nativeComment" @saved="load()" />

    <h2>Colonnes</h2>
    <div class="object-table-toolbar">
      <p aria-live="polite">{{ visibleColumns.length }} colonne(s) correspondante(s) · {{ columnFilterCount }} filtre(s) actif(s)</p>
      <div>
        <v-btn :disabled="columnFilterCount === 0" prepend-icon="mdi-filter-off-outline" size="small" variant="text" @click="resetColumnFilters">Reinitialiser les filtres des colonnes</v-btn>
        <v-btn :disabled="!columnSort.field.value" prepend-icon="mdi-sort-off" size="small" variant="text" @click="resetColumnSort">Reinitialiser le tri des colonnes</v-btn>
      </div>
    </div>
    <v-data-table-server class="data-table columns" :headers="columnHeaders" :items="pageColumns"
      :items-length="visibleColumns.length" :items-per-page="25" :page="columnPage" :sort-by="columnSortBy"
      :mobile="false" density="comfortable" hide-default-footer item-value="id"
      :no-data-text="obj.columns.length ? 'Aucune colonne ne correspond.' : 'Aucune colonne.'"
      @update:sort-by="updateColumnSort">
      <template #header.name="{ column, isSorted, getSortIcon }">
        <div class="data-table__header">
          <span>{{ column.title }} <v-icon v-if="isSorted(column)" :icon="getSortIcon(column)" aria-hidden="true" size="small" /></span>
          <TableColumnFilterMenu label="nom et sensibilite des colonnes" :active="Boolean(columnName.trim() || sensitive)" @clear="columnName = ''; sensitive = ''">
            <v-text-field v-model="columnName" label="Nom de colonne" aria-label="Nom de colonne" density="compact" variant="outlined" hide-details />
            <v-select v-model="sensitive" label="Sensible" aria-label="Sensible" :items="[{ title: 'Tous', value: '' }, { title: 'Oui', value: 'true' }, { title: 'Non', value: 'false' }]" density="compact" variant="outlined" hide-details />
          </TableColumnFilterMenu>
        </div>
      </template>
      <template #header.type="{ column, isSorted, getSortIcon }">
        <div class="data-table__header">
          <span>{{ column.title }} <v-icon v-if="isSorted(column)" :icon="getSortIcon(column)" aria-hidden="true" size="small" /></span>
          <TableColumnFilterMenu label="type de colonne" :active="Boolean(columnType.trim())" @clear="columnType = ''">
            <v-text-field v-model="columnType" label="Type de colonne" aria-label="Type de colonne" density="compact" variant="outlined" hide-details />
          </TableColumnFilterMenu>
        </div>
      </template>
      <template #header.nullable="{ column }">
        <div class="data-table__header">
          <span>{{ column.title }}</span>
          <TableColumnFilterMenu label="nullabilite" :active="Boolean(nullable)" @clear="nullable = ''">
            <v-select v-model="nullable" label="Nullable" aria-label="Nullable" :items="[{ title: 'Tous', value: '' }, { title: 'Oui', value: 'true' }, { title: 'Non', value: 'false' }]" density="compact" variant="outlined" hide-details />
          </TableColumnFilterMenu>
        </div>
      </template>
      <template #item.name="{ item }">
        {{ item.name }}
        <span v-if="item.isIdentity" class="badge">identite</span>
        <span v-if="item.isComputed" class="badge">calculee</span>
        <span v-if="item.annotation.isSensitive" class="badge warn">Sensible</span>
        <span v-if="item.annotation.enumValues.length" class="badge">Enumeration ({{ item.annotation.enumValues.length }})</span>
      </template>
      <template #item.nullable="{ item }">{{ item.isNullable ? 'oui' : 'non' }}</template>
      <template #item.default="{ item }">{{ item.defaultValue ?? '' }}</template>
      <template #item.comment="{ item }">{{ item.comment ?? '' }}</template>
      <template #item.description="{ item }">
        <span v-if="item.annotation.description">{{ item.annotation.description }}</span>
        <span v-else class="column-description__empty">Aucune description métier</span>
      </template>
      <template #item.action="{ item }">
        <v-btn color="primary" :aria-label="`Annoter la colonne ${item.name}`" prepend-icon="mdi-pencil-outline"
          size="small" variant="tonal" @click="editingColumn = { id: item.id, name: item.name, comment: item.comment }">
          Annoter
        </v-btn>
      </template>
    </v-data-table-server>
    <LocalTablePagination v-model="columnPage" :total="visibleColumns.length" label="des colonnes" />
    <template v-if="obj.retiredColumns.length">
      <h3>Colonnes retirees</h3>
      <ul><li v-for="c in obj.retiredColumns" :key="c.name">{{ c.name }} ({{ c.nativeType }})</li></ul>
    </template>

    <h2>Cles</h2>
    <p v-if="obj.primaryKey">Cle primaire {{ obj.primaryKey.name ?? '' }} : ({{ cols(obj.primaryKey.columns) }})</p>
    <p v-else>Pas de cle primaire.</p>
    <ul v-if="obj.uniqueConstraints.length">
      <li v-for="u in obj.uniqueConstraints" :key="u.name ?? cols(u.columns)">Unique {{ u.name ?? '' }} : ({{ cols(u.columns) }})</li>
    </ul>

    <h2>Cles etrangeres</h2>
    <ul class="fks">
      <li v-for="fk in obj.foreignKeys" :key="fk.name">
        {{ fk.name }} : ({{ cols(fk.columns) }}) &rarr;
        <RouterLink v-if="fk.referencedObjectId" :to="`/catalog/objects/${fk.referencedObjectId}`">{{ fk.referencedSchema }}.{{ fk.referencedObject }}</RouterLink>
        <span v-else>{{ fk.referencedSchema }}.{{ fk.referencedObject }} (hors catalogue)</span>
        ({{ cols(fk.referencedColumns) }})
      </li>
      <li v-if="!obj.foreignKeys.length">Aucune.</li>
    </ul>
    <h3>Referencee par</h3>
    <ul>
      <li v-for="r in obj.referencedBy" :key="`${r.objectId}-${r.foreignKey}`">
        <RouterLink :to="`/catalog/objects/${r.objectId}`">{{ r.qualifiedName }}</RouterLink>
        {{ r.foreignKey }} ({{ cols(r.columns) }}) &rarr; ({{ cols(r.referencedColumns) }})
      </li>
      <li v-if="!obj.referencedBy.length">Aucun objet.</li>
    </ul>

    <RelationsPanel :object="obj" />

    <h2>Index</h2>
    <div class="object-table-toolbar">
      <p aria-live="polite">{{ visibleIndexes.length }} index correspondant(s) · {{ indexFilterCount }} filtre(s) actif(s)</p>
      <div>
        <v-btn :disabled="indexFilterCount === 0" prepend-icon="mdi-filter-off-outline" size="small" variant="text" @click="resetIndexFilters">Reinitialiser les filtres des index</v-btn>
        <v-btn :disabled="!indexSort.field.value" prepend-icon="mdi-sort-off" size="small" variant="text" @click="resetIndexSort">Reinitialiser le tri des index</v-btn>
      </div>
    </div>
    <v-data-table-server class="data-table indexes" :headers="indexHeaders" :items="pageIndexes"
      :items-length="visibleIndexes.length" :items-per-page="25" :page="indexPage" :sort-by="indexSortBy"
      :mobile="false" density="comfortable" hide-default-footer item-value="name"
      :no-data-text="obj.indexes.length ? 'Aucun index ne correspond.' : 'Aucun index.'"
      @update:sort-by="updateIndexSort">
      <template #header.name="{ column, isSorted, getSortIcon }">
        <div class="data-table__header">
          <span>{{ column.title }} <v-icon v-if="isSorted(column)" :icon="getSortIcon(column)" aria-hidden="true" size="small" /></span>
          <TableColumnFilterMenu label="nom d'index" :active="Boolean(indexName.trim())" @clear="indexName = ''">
            <v-text-field v-model="indexName" label="Nom d'index" aria-label="Nom d'index" density="compact" variant="outlined" hide-details />
          </TableColumnFilterMenu>
        </div>
      </template>
      <template #header.unique="{ column, isSorted, getSortIcon }">
        <div class="data-table__header">
          <span>{{ column.title }} <v-icon v-if="isSorted(column)" :icon="getSortIcon(column)" aria-hidden="true" size="small" /></span>
          <TableColumnFilterMenu label="unicite" :active="Boolean(indexUnique)" @clear="indexUnique = ''">
            <v-select v-model="indexUnique" label="Unicite" aria-label="Unicite" :items="[{ title: 'Tous', value: '' }, { title: 'Unique', value: 'true' }, { title: 'Non unique', value: 'false' }]" density="compact" variant="outlined" hide-details />
          </TableColumnFilterMenu>
        </div>
      </template>
      <template #item.name="{ item }">{{ item.name }} <span v-if="item.isPrimaryKey" class="badge">PK</span></template>
      <template #item.unique="{ item }">{{ item.isUnique ? 'oui' : 'non' }}</template>
      <template #item.columns="{ item }">{{ item.columns.map((c) => `${c.name ?? c.expression}${c.isDescending ? ' DESC' : ''}${c.isIncluded ? ' (incluse)' : ''}`).join(', ') }}</template>
      <template #item.filter="{ item }">{{ item.filter ?? '' }}</template>
    </v-data-table-server>
    <LocalTablePagination v-model="indexPage" :total="visibleIndexes.length" label="des index" />
    <ColumnAnnotationDialog v-if="editingColumn" :column-id="editingColumn.id" :column-name="editingColumn.name"
      :native-comment="editingColumn.comment" @close="editingColumn = null" @saved="load(); editingColumn = null" />
  </template>
</template>

<style scoped>
.object-table-toolbar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 0.75rem 1rem;
  margin-bottom: 0.65rem;
}

.object-table-toolbar p {
  margin: 0;
  color: var(--color-muted);
  font-size: 0.85rem;
}

.object-table-toolbar > div {
  display: flex;
  flex-wrap: wrap;
  gap: 0.4rem;
}
</style>
