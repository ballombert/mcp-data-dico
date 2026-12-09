<script setup lang="ts">
import { computed, ref } from 'vue'
import { ApiError, describe } from '../../api/client'
import type { Preview } from '../../api/types'
import { importApi } from '../import/importApi'

const props = defineProps<{ preview: Preview }>()
const emit = defineEmits<{ mapped: [preview: Preview] }>()
const selections = ref<Record<string, string>>({})
const error = ref('')
const lineErrors = ref<Record<string, string>>({})
const busy = ref(false)

const candidates = computed(() => props.preview.diff?.renameCandidates ?? { from: [], to: [] })
const renamed = computed(() => new Set(
  (props.preview.diff?.items ?? []).filter(item => item.change === 'renamed').map(item => `${item.schema}.${item.name}`),
))
const selectedKeys = computed(() => candidates.value.to
  .map(target => targetKey(target.schema, target.name))
  .filter(key => selections.value[key]))
const translations: Record<string, string> = {
  'rename-source-not-found': 'objet disparu inconnu',
  'rename-source-absent': 'objet disparu non candidat',
  'rename-target-not-added': 'nouvel objet absent',
  'rename-target-exists': 'identite deja presente',
  'rename-duplicate-source': 'objet disparu associe plusieurs fois',
  'rename-duplicate-target': 'nouvel objet associe plusieurs fois',
}

function targetKey(schema: string, name: string) {
  return `${schema}.${name}`
}

async function verify() {
  busy.value = true
  error.value = ''
  lineErrors.value = {}
  try {
    const items = candidates.value.to.flatMap(target => {
      const id = selections.value[targetKey(target.schema, target.name)]
      return id ? [{ fromObjectId: Number(id), to: { schema: target.schema, name: target.name } }] : []
    })
    emit('mapped', await importApi.renames(props.preview.previewId!, items))
  } catch (e) {
    error.value = describe(e)
    if (e instanceof ApiError) {
      for (const issue of e.errors) {
        const index = Number(issue.path.match(/^items\[(\d+)\]/)?.[1])
        const key = Number.isFinite(index) ? (selectedKeys.value[index] ?? String(index)) : issue.path
        lineErrors.value[key] = translations[issue.code] ?? issue.code
      }
    }
  } finally {
    busy.value = false
  }
}

</script>

<template>
  <section data-test="rename-mapping">
    <h2>Renommages explicites</h2>
    <p>Aucune association n'est deduite automatiquement.</p>
    <div class="rename-grid">
      <div>
        <h3>Objets disparus</h3>
        <ul>
          <li v-for="source in candidates.from" :key="String(source.objectId)">{{ source.schema }}.{{ source.name }} ({{ source.kind }})</li>
        </ul>
      </div>
      <div>
        <h3>Objets nouveaux</h3>
        <ul>
          <li v-for="target in candidates.to" :key="targetKey(target.schema, target.name)">
            {{ target.schema }}.{{ target.name }}
            <select v-model="selections[targetKey(target.schema, target.name)]" :aria-label="`Source pour ${target.name}`">
              <option value="">Aucune association</option>
              <option v-for="source in candidates.from" :key="String(source.objectId)" :value="String(source.objectId)">
                {{ source.schema }}.{{ source.name }}
              </option>
            </select>
            <span v-if="renamed.has(targetKey(target.schema, target.name))" class="badge">associe</span>
            <span v-if="lineErrors[targetKey(target.schema, target.name)]" class="error">
              {{ lineErrors[targetKey(target.schema, target.name)] }}
            </span>
          </li>
        </ul>
      </div>
    </div>
    <button :disabled="busy" data-test="verify-renames" @click="verify">Verifier</button>
    <p v-if="error" class="error" data-test="rename-error">{{ error }}</p>
  </section>
</template>

<style scoped>
.rename-grid { display: grid; grid-template-columns: 1fr 1fr; gap: 1rem; }
.rename-grid select { display: block; margin-top: .25rem; }
</style>
