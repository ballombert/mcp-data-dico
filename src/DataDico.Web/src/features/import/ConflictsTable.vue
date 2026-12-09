<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue'
import { ApiError, describe } from '../../api/client'
import type { ConflictItem, Preview } from '../../api/types'
import { importApi } from './importApi'
import ImportTableFilter from './ImportTableFilter.vue'

const props = defineProps<{ previewId: string }>()
const emit = defineEmits<{ resolved: [preview: Preview] }>()
const items = ref<ConflictItem[]>([])
const page = ref(1)
const total = ref(0)
const allTotal = ref(0)
const pageSize = 20
const busy = ref(false)
const choicesLoading = ref(true)
const choicesReady = ref(false)
const saving = ref(false)
const error = ref('')
const filters = reactive({ target: '', choice: '', sort: '', direction: 'asc' })
const choiceOptions = [
  { value: 'keep-local', label: 'Conserver le local' },
  { value: 'replace', label: 'Remplacer' },
]
const choices = new Map<string, 'keep-local' | 'replace'>()
let latestRequest = 0
let choicesVersion: number | undefined

async function load() {
  const request = ++latestRequest
  busy.value = true
  error.value = ''
  try {
    const response = await importApi.conflicts(props.previewId, page.value, pageSize, filters)
    if (request !== latestRequest) return
    if (choicesVersion !== response.previewVersion) {
      choicesReady.value = false
      throw new Error("L'aperçu a changé. Rechargez la page avant de résoudre les conflits.")
    }
    items.value = response.items
    total.value = response.total
    response.items.forEach(item => choices.set(item.id, item.choice))
    if (page.value > Math.max(1, Math.ceil(total.value / pageSize))) {
      page.value = Math.max(1, Math.ceil(total.value / pageSize))
      await load()
    }
  } catch (e) {
    if (request === latestRequest) error.value = describe(e)
  } finally {
    if (request === latestRequest) busy.value = false
  }
}

async function loadChoices() {
  let currentPage = 1
  let response
  let version: number | undefined
  do {
    response = await importApi.conflicts(props.previewId, currentPage, 500)
    if (version !== undefined && response.previewVersion !== version)
      throw new Error("L'aperçu a changé pendant le chargement des conflits. Rechargez la page.")
    version = response.previewVersion
    response.items.forEach(item => choices.set(item.id, item.choice))
    currentPage++
  } while (currentPage <= Math.ceil(response.total / 500))
  choicesVersion = version
  allTotal.value = response.total
}

function resetPageAndLoad() {
  page.value = 1
  void load()
}

function toggleSort(field: 'target' | 'choice') {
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

async function resolve(choice: 'keep-local' | 'replace', id?: string) {
  if (!choicesReady.value || choicesVersion === undefined) return
  saving.value = true
  busy.value = true
  error.value = ''
  try {
    const updatedChoices = new Map(choices)
    if (id) {
      updatedChoices.set(id, choice)
    } else {
      for (const conflictId of updatedChoices.keys()) updatedChoices.set(conflictId, choice)
    }
    const replaceCount = [...updatedChoices.values()].filter(value => value === 'replace').length
    const base = replaceCount > updatedChoices.size / 2 ? 'replace' : 'keep-local'
    const exceptions = [...updatedChoices]
      .filter(([, itemChoice]) => itemChoice !== base)
      .map(([itemId, itemChoice]) => ({ id: itemId, choice: itemChoice }))
    latestRequest++
    const updated = await importApi.resolve(
      props.previewId,
      choicesVersion,
      id ? base : choice,
      id ? exceptions : [],
    )
    choices.clear()
    updatedChoices.forEach((value, key) => choices.set(key, value))
    choicesVersion = updated.previewVersion
    emit('resolved', updated)
    await load()
  } catch (e) {
    if (e instanceof ApiError && e.code === 'preview-changed') choicesReady.value = false
    error.value = describe(e)
  } finally {
    busy.value = false
    saving.value = false
  }
}

function target(item: ConflictItem) {
  if (item.target.type === 'relation') return `Relation ${item.target.relationKey}`
  return [item.target.schema, item.target.object, item.target.column].filter(Boolean).join('.')
}

function value(item: Record<string, unknown>) {
  return JSON.stringify(item, null, 2)
}

function resetFilters() {
  filters.target = ''
  filters.choice = ''
  resetPageAndLoad()
}

function resetSort() {
  filters.sort = ''
  filters.direction = 'asc'
  resetPageAndLoad()
}

onMounted(async () => {
  try {
    await loadChoices()
    choicesReady.value = true
    await load()
  } catch (e) {
    error.value = describe(e)
  } finally {
    choicesLoading.value = false
  }
})
</script>

<template>
  <section>
    <h2>Conflits d'annotations</h2>
    <p>
      <button type="button" :disabled="choicesLoading || saving || !choicesReady" @click="resetFilters">Réinitialiser les filtres</button>
      <button type="button" :disabled="choicesLoading || saving || !choicesReady" @click="resetSort">Réinitialiser le tri</button>
    </p>
    <p v-if="!busy && !error && choicesReady" aria-live="polite">
      {{ total }} conflit(s) correspondant(s) aux filtres, sur {{ allTotal }} au total.
      <span v-if="total">Page {{ page }} / {{ Math.ceil(total / pageSize) }}</span>
    </p>
    <p>Les actions « Tout conserver » et « Tout remplacer » portent sur les {{ allTotal }} conflits de l'aperçu,
      y compris ceux masqués par les filtres ou la pagination.</p>
    <p>
      <button :disabled="busy || !choicesReady || allTotal === 0" @click="resolve('keep-local')">Tout conserver</button>
      <button :disabled="busy || !choicesReady || allTotal === 0" @click="resolve('replace')">Tout remplacer</button>
    </p>
    <p v-if="busy || choicesLoading" role="status">Chargement des conflits…</p>
    <p v-if="error" class="error" role="alert">{{ error }}</p>
    <p v-if="!busy && !error && allTotal === 0">Aucun conflit dans cet aperçu.</p>
    <p v-else-if="!busy && !error && total === 0">Aucun conflit ne correspond aux filtres.</p>
    <table data-test="conflicts-table">
      <thead>
        <tr>
          <th :aria-sort="sortState('target')">
            <button type="button" :disabled="choicesLoading || saving || !choicesReady" @click="toggleSort('target')">Cible <span v-if="filters.sort === 'target'" aria-hidden="true">{{ filters.direction === 'asc' ? '↑' : '↓' }}</span></button>
            <ImportTableFilter label="Cible" :model-value="filters.target" :disabled="choicesLoading || saving || !choicesReady"
              @apply="filters.target = $event; resetPageAndLoad()" />
          </th>
          <th>Local</th><th>Importé</th>
          <th :aria-sort="sortState('choice')">
            <button type="button" :disabled="choicesLoading || saving || !choicesReady" @click="toggleSort('choice')">Choix <span v-if="filters.sort === 'choice'" aria-hidden="true">{{ filters.direction === 'asc' ? '↑' : '↓' }}</span></button>
            <ImportTableFilter label="Choix de résolution" :model-value="filters.choice" :options="choiceOptions"
              :disabled="choicesLoading || saving || !choicesReady" @apply="filters.choice = $event; resetPageAndLoad()" />
          </th>
        </tr>
      </thead>
      <tbody v-if="!busy && !error && choicesReady">
        <tr v-for="item in items" :key="item.id">
          <td>{{ target(item) }}</td>
          <td><pre :class="{ changed: item.differences.length }">{{ value(item.local) }}</pre></td>
          <td><pre :class="{ changed: item.differences.length }">{{ value(item.incoming) }}</pre></td>
          <td>
            <label><input type="radio" :name="item.id" value="keep-local" :checked="item.choice === 'keep-local'"
              :disabled="busy || choicesLoading" @change="resolve('keep-local', item.id)" />Conserver le local</label>
            <label><input type="radio" :name="item.id" value="replace" :checked="item.choice === 'replace'"
              :disabled="busy || choicesLoading" @change="resolve('replace', item.id)" />Remplacer</label>
          </td>
        </tr>
      </tbody>
    </table>
    <nav v-if="!busy && !error && !choicesLoading && choicesReady" aria-label="Pagination des conflits">
      <button :disabled="busy || page === 1" @click="page--; load()">Précédent</button>
      <span>Page {{ page }} / {{ Math.max(1, Math.ceil(total / pageSize)) }}</span>
      <button :disabled="busy || page * pageSize >= total" @click="page++; load()">Suivant</button>
    </nav>
  </section>
</template>

<style scoped>
table { width: 100%; }
pre { margin: 0; white-space: pre-wrap; }
.changed { background: #fff2a8; }
label { display: block; }
</style>
