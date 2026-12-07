<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import { ApiError, describe } from '../../api/client'
import type { ApplyResult, Preview } from '../../api/types'
import DiffTable from './DiffTable.vue'
import SourceResolution from './SourceResolution.vue'
import { importApi, type Resolution } from './importApi'

const route = useRoute()
const file = ref<File | null>(null)
const operationId = ref<string | null>((route.query.operation as string) ?? null)
const preview = ref<Preview | null>(null)
const result = ref<ApplyResult | null>(null)
const error = ref('')
const issues = ref<ApiError['errors']>([])
const busy = ref(false)

async function run<T>(fn: () => Promise<T>): Promise<T | undefined> {
  busy.value = true
  error.value = ''
  issues.value = []
  try {
    return await fn()
  } catch (e) {
    error.value = describe(e)
    if (e instanceof ApiError) issues.value = e.errors
  } finally {
    busy.value = false
  }
}

async function load(r: Resolution = {}) {
  result.value = null
  const p = await run(() =>
    operationId.value ? importApi.previewOperation(operationId.value, r) : importApi.previewFile(file.value!, r),
  )
  preview.value = p ?? null
}

function pick(e: Event) {
  file.value = (e.target as HTMLInputElement).files?.[0] ?? null
  operationId.value = null
  if (file.value) load()
}

async function apply() {
  const r = await run(() => importApi.apply(preview.value!.previewId!))
  if (r) {
    result.value = r
    preview.value = null
  }
}

async function discard() {
  if (preview.value?.previewId) await run(() => importApi.discard(preview.value!.previewId!))
  preview.value = null
}

onMounted(() => {
  if (operationId.value) load()
})
</script>

<template>
  <h1>Import</h1>
  <p>
    <label>Fichier JSON : <input type="file" accept="application/json,.json" data-test="file" @change="pick" /></label>
    <span v-if="operationId"> ou instantane de l'operation <code>{{ operationId }}</code></span>
  </p>
  <p v-if="busy">Traitement...</p>
  <div v-if="error" class="error" data-test="import-error">
    {{ error }}
    <ul v-if="issues.length"><li v-for="i in issues" :key="i.path + i.code">{{ i.path }} : {{ i.message }}</li></ul>
  </div>
  <template v-if="preview">
    <p>
      <strong>{{ preview.document.sourceName }}</strong> ({{ preview.document.engine }}) -
      schemas {{ preview.document.schemas.join(', ') }} - {{ preview.document.objectCount }} objet(s)
      <span v-if="!preview.document.complete" class="badge warn">incomplet : aucun retrait</span>
    </p>
    <ul v-if="preview.warnings.length"><li v-for="w in preview.warnings" :key="w">{{ w }}</li></ul>
    <SourceResolution v-if="preview.status === 'source-resolution-required'" :preview="preview" @resolve="load" />
    <template v-else-if="preview.diff">
      <p>Cible : {{ preview.target?.displayName }} ({{ preview.target?.match }})</p>
      <DiffTable :diff="preview.diff" />
      <button :disabled="busy" data-test="apply" @click="apply">Appliquer</button>
      <button :disabled="busy" @click="discard">Abandonner</button>
    </template>
  </template>
  <p v-if="result" class="ok" data-test="import-result">
    Import {{ result.result === 'no-changes' ? 'sans changement' : 'applique' }} :
    {{ result.counts.added }} ajoute(s), {{ result.counts.modified }} modifie(s), {{ result.counts.retired }} retire(s),
    {{ result.counts.reactivated }} reactive(s).
    <RouterLink :to="{ path: '/catalog', query: { sourceId: result.sourceId } }">Voir le catalogue</RouterLink>
  </p>
</template>
