<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { describe } from '../../api/client'
import type { ConflictItem, Preview } from '../../api/types'
import { importApi } from './importApi'

const props = defineProps<{ previewId: string }>()
const emit = defineEmits<{ resolved: [preview: Preview] }>()
const items = ref<ConflictItem[]>([])
const page = ref(1)
const total = ref(0)
const pageSize = 20
const busy = ref(false)
const error = ref('')
const choices = new Map<string, 'keep-local' | 'replace'>()

async function load() {
  busy.value = true
  error.value = ''
  try {
    const response = await importApi.conflicts(props.previewId, page.value, pageSize)
    items.value = response.items
    total.value = response.total
    response.items.forEach(item => choices.set(item.id, item.choice))
  } catch (e) {
    error.value = describe(e)
  } finally {
    busy.value = false
  }
}

async function loadChoices() {
  let p = 1
  let response
  do {
    response = await importApi.conflicts(props.previewId, p++, 500)
    response.items.forEach(item => choices.set(item.id, item.choice))
  } while (p <= Math.ceil(response.total / 500))
}

async function resolve(choice: 'keep-local' | 'replace', id?: string) {
  busy.value = true
  error.value = ''
  try {
    if (id) choices.set(id, choice)
    else choices.forEach((_, key) => choices.set(key, choice))
    const explicit = [...choices].map(([itemId, itemChoice]) => ({ id: itemId, choice: itemChoice }))
    const updated = await importApi.resolve(props.previewId, id ? undefined : choice, id ? explicit : [])
    emit('resolved', updated)
    await load()
  } catch (e) {
    error.value = describe(e)
  } finally {
    busy.value = false
  }
}

function target(item: ConflictItem) {
  if (item.target.type === 'relation') return `Relation ${item.target.relationKey}`
  return [item.target.schema, item.target.object, item.target.column].filter(Boolean).join('.')
}

function value(item: Record<string, unknown>) {
  return JSON.stringify(item, null, 2)
}

onMounted(async () => {
  await load()
  await loadChoices()
})
</script>

<template>
  <section>
    <h2>Conflits d'annotations</h2>
    <p>
      <button :disabled="busy" @click="resolve('keep-local')">Tout conserver</button>
      <button :disabled="busy" @click="resolve('replace')">Tout remplacer</button>
    </p>
    <p v-if="error" class="error">{{ error }}</p>
    <table data-test="conflicts-table">
      <thead><tr><th>Cible</th><th>Local</th><th>Importe</th><th>Choix</th></tr></thead>
      <tbody>
        <tr v-for="item in items" :key="item.id">
          <td>{{ target(item) }}</td>
          <td><pre :class="{ changed: item.differences.length }">{{ value(item.local) }}</pre></td>
          <td><pre :class="{ changed: item.differences.length }">{{ value(item.incoming) }}</pre></td>
          <td>
            <label><input type="radio" :name="item.id" value="keep-local" :checked="item.choice === 'keep-local'"
              :disabled="busy" @change="resolve('keep-local', item.id)" />Conserver le local</label>
            <label><input type="radio" :name="item.id" value="replace" :checked="item.choice === 'replace'"
              :disabled="busy" @change="resolve('replace', item.id)" />Remplacer</label>
          </td>
        </tr>
      </tbody>
    </table>
    <p v-if="total > pageSize">
      <button :disabled="busy || page === 1" @click="page--; load()">Precedent</button>
      Page {{ page }}
      <button :disabled="busy || page * pageSize >= total" @click="page++; load()">Suivant</button>
    </p>
  </section>
</template>

<style scoped>
table { width: 100%; }
pre { margin: 0; white-space: pre-wrap; }
.changed { background: #fff2a8; }
label { display: block; }
</style>
