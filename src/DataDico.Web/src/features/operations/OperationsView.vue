<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { describe } from '../../api/client'
import type { Operation } from '../../api/types'
import { operationsApi } from './operationsApi'
import { containsText, sortRows, useTableSort } from '../tableSort'
import LocalTableFilter from '../LocalTableFilter.vue'
import LocalTablePagination from '../LocalTablePagination.vue'

const ops = ref<Operation[]>([])
const error = ref('')
const loading = ref(true)
const source = ref('')
const state = ref('')
type OperationSort = 'start' | 'source' | 'state' | 'objects'
const sort = useTableSort<OperationSort>()
const page = ref(1)
const visibleOps = computed(() => {
  const rows = ops.value.filter(op => containsText(op.sourceName, source.value) && (!state.value || op.state === state.value))
  const field = sort.field.value
  if (!field) return rows
  return sortRows(rows, sort.direction.value, op => {
    switch (field) {
      case 'start': return Date.parse(op.startedAt)
      case 'source': return op.sourceName
      case 'state': return op.state
      case 'objects': return op.counters.objects
    }
  }, op => op.id)
})
const pageOps = computed(() => visibleOps.value.slice((page.value - 1) * 25, page.value * 25))
watch([source, state, sort.field, sort.direction], () => { page.value = 1 }, { flush: 'sync' })
watch(() => visibleOps.value.length, total => { page.value = Math.min(page.value, Math.max(1, Math.ceil(total / 25))) }, { flush: 'sync' })
function resetFilters() { source.value = ''; state.value = ''; page.value = 1 }
function resetSort() { sort.reset(); page.value = 1 }
onMounted(async () => {
  try {
    ops.value = await operationsApi.list()
  } catch (e) {
    error.value = describe(e)
  } finally {
    loading.value = false
  }
})
</script>

<template>
  <h1>Operations</h1>
  <p class="error">{{ error }}</p>
  <div>
    <button type="button" @click="resetFilters">Reinitialiser les filtres</button>
    <button type="button" @click="resetSort">Reinitialiser le tri</button>
  </div>
  <p v-if="loading">Chargement...</p>
  <p v-else-if="!error" aria-live="polite">{{ visibleOps.length }} operation(s) correspondante(s)</p>
  <p v-if="!loading && !error && ops.length === 0">Aucune operation depuis le demarrage.</p>
  <p v-else-if="!loading && !error && visibleOps.length === 0">Aucune operation ne correspond.</p>
  <table v-if="!loading && !error && ops.length">
    <thead><tr>
      <th :aria-sort="sort.state('start')"><button @click="sort.toggle('start')">Debut <span aria-hidden="true">{{ sort.symbol('start') }}</span></button></th>
      <th :aria-sort="sort.state('source')"><button @click="sort.toggle('source')">Source <span aria-hidden="true">{{ sort.symbol('source') }}</span></button><LocalTableFilter label="source" :summary="source"><label>Source <input v-model="source" /></label></LocalTableFilter></th>
      <th :aria-sort="sort.state('state')"><button @click="sort.toggle('state')">Etat <span aria-hidden="true">{{ sort.symbol('state') }}</span></button><LocalTableFilter label="etat" :summary="state"><label>Etat <select v-model="state"><option value="">Tous</option><option value="pending">En attente</option><option value="running">En cours</option><option value="succeeded">Reussie</option><option value="failed">Echouee</option><option value="cancelled">Annulee</option></select></label></LocalTableFilter></th>
      <th :aria-sort="sort.state('objects')"><button @click="sort.toggle('objects')">Objets <span aria-hidden="true">{{ sort.symbol('objects') }}</span></button></th>
    </tr></thead>
    <tbody>
      <tr v-for="op in pageOps" :key="op.id">
        <td><RouterLink :to="`/operations/${op.id}`">{{ new Date(op.startedAt).toLocaleString() }}</RouterLink></td>
        <td>{{ op.sourceName }}</td>
        <td>{{ op.state }} <span v-if="op.snapshotComplete === false" class="badge warn">incomplet</span></td>
        <td>{{ op.counters.objects }}</td>
      </tr>
    </tbody>
  </table>
  <LocalTablePagination v-if="!loading && !error" v-model="page" :total="visibleOps.length" label="des operations" />
</template>
