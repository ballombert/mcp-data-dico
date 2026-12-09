<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { describe } from '../../api/client'
import type { DiffItem } from '../../api/types'
import { importApi } from '../import/importApi'

const props = defineProps<{ previewId: string }>()
const items = ref<DiffItem[]>([])
const annotatedOnly = ref(false)
const page = ref(1)
const total = ref(0)
const pageSize = 25
const busy = ref(false)
const error = ref('')

async function load() {
  busy.value = true
  error.value = ''
  try {
    const result = await importApi.changes(props.previewId, annotatedOnly.value, page.value, pageSize)
    items.value = result.items
    total.value = result.total
  } catch (e) {
    error.value = describe(e)
  } finally {
    busy.value = false
  }
}

watch(() => props.previewId, load)
watch(annotatedOnly, () => {
  page.value = 1
  load()
})
onMounted(load)

function value(value?: string | null) {
  return value === null || value === undefined || value === '' ? '—' : value
}
</script>

<template>
  <section data-test="drift-details">
    <h2>Derive technique</h2>
    <label><input v-model="annotatedOnly" type="checkbox" data-test="annotated-only" /> Seulement les elements annotes</label>
    <p v-if="busy">Chargement...</p>
    <p v-if="error" class="error">{{ error }}</p>
    <table v-if="items.length">
      <thead><tr><th>Changement</th><th>Colonne</th><th>Avant</th><th>Apres</th><th></th></tr></thead>
      <tbody>
        <template v-for="item in items" :key="`${item.schema}.${item.name}`">
          <tr v-for="change in item.changes" :key="`${item.name}.${change.code}.${change.column ?? ''}`">
            <td><code>{{ change.code }}</code><br /><small>{{ item.schema }}.{{ item.name }}</small></td>
            <td>{{ change.column ?? '—' }}</td>
            <td>{{ value(change.before) }}</td>
            <td>{{ value(change.after) }}<span v-if="change.truncated"> … (tronque)</span></td>
            <td><span v-if="change.annotated" class="badge">Annote</span></td>
          </tr>
        </template>
      </tbody>
    </table>
    <p v-else-if="!busy">Aucun changement.</p>
    <nav v-if="total > pageSize">
      <button :disabled="page === 1 || busy" @click="page--; load()">Precedent</button>
      <span>Page {{ page }} / {{ Math.ceil(total / pageSize) }}</span>
      <button :disabled="page * pageSize >= total || busy" @click="page++; load()">Suivant</button>
    </nav>
  </section>
</template>
