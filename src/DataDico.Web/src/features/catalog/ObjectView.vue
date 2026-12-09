<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { describe } from '../../api/client'
import type { CatalogObject } from '../../api/types'
import { catalogApi } from './catalogApi'
import AnnotationEditor from './AnnotationEditor.vue'
import ColumnAnnotationDialog from './ColumnAnnotationDialog.vue'
import RelationsPanel from '../relations/RelationsPanel.vue'
import { containsText, sortRows, useTableSort } from '../tableSort'
import LocalTableFilter from '../LocalTableFilter.vue'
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
const columnSort = useTableSort<'ordinal' | 'name' | 'type'>()
const indexSort = useTableSort<'name' | 'unique'>()
const columnPage = ref(1)
const indexPage = ref(1)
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
    <div>
      <button type="button" @click="resetColumnFilters">Reinitialiser les filtres des colonnes</button>
      <button type="button" @click="resetColumnSort">Reinitialiser le tri des colonnes</button>
    </div>
    <p aria-live="polite">{{ visibleColumns.length }} colonne(s) correspondante(s)</p>
    <p v-if="!visibleColumns.length">{{ obj.columns.length ? 'Aucune colonne ne correspond.' : 'Aucune colonne.' }}</p>
    <table v-if="obj.columns.length" class="columns">
      <thead><tr>
        <th :aria-sort="columnSort.state('ordinal')"><button @click="columnSort.toggle('ordinal')"># <span aria-hidden="true">{{ columnSort.symbol('ordinal') }}</span></button></th>
        <th :aria-sort="columnSort.state('name')"><button @click="columnSort.toggle('name')">Nom <span aria-hidden="true">{{ columnSort.symbol('name') }}</span></button><LocalTableFilter label="nom et sensibilite des colonnes" :summary="[columnName, sensitive && `Sensible : ${sensitive === 'true' ? 'oui' : 'non'}`].filter(Boolean).join(', ')"><label>Nom de colonne <input v-model="columnName" /></label><label>Sensible <select v-model="sensitive"><option value="">Tous</option><option value="true">Oui</option><option value="false">Non</option></select></label></LocalTableFilter></th>
        <th :aria-sort="columnSort.state('type')"><button @click="columnSort.toggle('type')">Type <span aria-hidden="true">{{ columnSort.symbol('type') }}</span></button><LocalTableFilter label="type de colonne" :summary="columnType"><label>Type de colonne <input v-model="columnType" /></label></LocalTableFilter></th>
        <th>Null <LocalTableFilter label="nullabilite" :summary="nullable ? (nullable === 'true' ? 'oui' : 'non') : ''"><label>Nullable <select v-model="nullable"><option value="">Tous</option><option value="true">Oui</option><option value="false">Non</option></select></label></LocalTableFilter></th><th>Defaut</th><th>Commentaire natif</th><th>Description métier</th><th>Action</th>
      </tr></thead>
      <tbody>
        <tr v-for="c in pageColumns" :key="c.id">
          <td>{{ c.ordinal }}</td>
          <td>{{ c.name }}
            <span v-if="c.isIdentity" class="badge">identite</span>
            <span v-if="c.isComputed" class="badge">calculee</span>
            <span v-if="c.annotation.isSensitive" class="badge warn">Sensible</span>
            <span v-if="c.annotation.enumValues.length" class="badge">Enumeration ({{ c.annotation.enumValues.length }})</span>
          </td>
          <td>{{ c.nativeType }}</td>
          <td>{{ c.isNullable ? 'oui' : 'non' }}</td>
          <td>{{ c.defaultValue ?? '' }}</td>
          <td>{{ c.comment ?? '' }}</td>
          <td class="column-description">
            <template v-if="c.annotation.description">{{ c.annotation.description }}</template>
            <span v-else class="column-description__empty">Aucune description métier</span>
          </td>
          <td class="column-action">
            <v-btn
              color="primary"
              :aria-label="`Annoter la colonne ${c.name}`"
              prepend-icon="mdi-pencil-outline"
              size="small"
              variant="tonal"
              @click="editingColumn = { id: c.id, name: c.name, comment: c.comment }"
            >
              Annoter
            </v-btn>
          </td>
        </tr>
      </tbody>
    </table>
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
    <div>
      <button type="button" @click="resetIndexFilters">Reinitialiser les filtres des index</button>
      <button type="button" @click="resetIndexSort">Reinitialiser le tri des index</button>
    </div>
    <p aria-live="polite">{{ visibleIndexes.length }} index correspondant(s)</p>
    <p v-if="!visibleIndexes.length">{{ obj.indexes.length ? 'Aucun index ne correspond.' : 'Aucun index.' }}</p>
    <table v-if="obj.indexes.length">
      <thead><tr>
        <th :aria-sort="indexSort.state('name')"><button @click="indexSort.toggle('name')">Nom <span aria-hidden="true">{{ indexSort.symbol('name') }}</span></button><LocalTableFilter label="nom d'index" :summary="indexName"><label>Nom d'index <input v-model="indexName" /></label></LocalTableFilter></th>
        <th :aria-sort="indexSort.state('unique')"><button @click="indexSort.toggle('unique')">Unique <span aria-hidden="true">{{ indexSort.symbol('unique') }}</span></button><LocalTableFilter label="unicite" :summary="indexUnique ? (indexUnique === 'true' ? 'unique' : 'non unique') : ''"><label>Unicite <select v-model="indexUnique"><option value="">Tous</option><option value="true">Unique</option><option value="false">Non unique</option></select></label></LocalTableFilter></th>
        <th>Colonnes</th><th>Filtre</th>
      </tr></thead>
      <tbody>
        <tr v-for="ix in pageIndexes" :key="ix.name">
          <td>{{ ix.name }} <span v-if="ix.isPrimaryKey" class="badge">PK</span></td>
          <td>{{ ix.isUnique ? 'oui' : 'non' }}</td>
          <td>{{ ix.columns.map((c) => `${c.name ?? c.expression}${c.isDescending ? ' DESC' : ''}${c.isIncluded ? ' (incluse)' : ''}`).join(', ') }}</td>
          <td>{{ ix.filter ?? '' }}</td>
        </tr>
      </tbody>
    </table>
    <LocalTablePagination v-model="indexPage" :total="visibleIndexes.length" label="des index" />
    <ColumnAnnotationDialog v-if="editingColumn" :column-id="editingColumn.id" :column-name="editingColumn.name"
      :native-comment="editingColumn.comment" @close="editingColumn = null" @saved="load(); editingColumn = null" />
  </template>
</template>
