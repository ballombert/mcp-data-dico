<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { ApiError, describe } from '../../api/client'
import type { ApplyResult, Preview } from '../../api/types'
import DiffTable from './DiffTable.vue'
import ConflictsTable from './ConflictsTable.vue'
import SourceResolution from './SourceResolution.vue'
import RetirementSummary from '../sync/RetirementSummary.vue'
import RenameMappingPanel from '../sync/RenameMappingPanel.vue'
import { importApi, type Resolution } from './importApi'
import ImportFileButton from '../ImportFileButton.vue'

const props = defineProps<{ initialFile?: File }>()
const emit = defineEmits<{ applied: [result: ApplyResult]; busy: [busy: boolean] }>()
const route = useRoute()
const file = ref<File | null>(props.initialFile ?? null)
const operationId = ref<string | null>(props.initialFile ? null : (route.query.operation as string) ?? null)
const preview = ref<Preview | null>(null)
const result = ref<ApplyResult | null>(null)
const error = ref('')
const issues = ref<ApiError['errors']>([])
const busy = ref(false)
const banner = ref('')
const confirming = ref(false)
const lastResolution = ref<Resolution>({})
watch(busy, value => emit('busy', value), { flush: 'sync' })

function replacementCount() {
  const items = [...(preview.value?.annotations.items ?? []), ...(preview.value?.relations.items ?? [])]
  return items.filter(item => (item as { choice?: string }).choice === 'replace').length
}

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
  lastResolution.value = r
  confirming.value = false
  result.value = null
  const p = await run(() =>
    operationId.value ? importApi.previewOperation(operationId.value, r) : importApi.previewFile(file.value!, r),
  )
  preview.value = p ?? null
}

function pick(selected: File) {
  file.value = selected
  operationId.value = null
  void load()
}

async function apply() {
  try {
    busy.value = true
    error.value = ''
    const r = await importApi.apply(preview.value!.previewId!, preview.value!.previewVersion)
    result.value = r
    preview.value = null
    confirming.value = false
    emit('applied', r)
  } catch (e) {
    if (e instanceof ApiError && e.code === 'preview-stale') {
      banner.value = 'Le catalogue a change depuis l\'apercu : verifiez de nouveau les conflits.'
      await load(lastResolution.value)
      return
    }
    error.value = describe(e)
  } finally {
    busy.value = false
  }
}

async function discard() {
  if (preview.value?.previewId) await run(() => importApi.discard(preview.value!.previewId!))
  preview.value = null
}

onMounted(() => {
  if (operationId.value || file.value) void load()
})
</script>

<template>
  <h1 v-if="!initialFile">Import</h1>
  <p>
    <ImportFileButton :disabled="busy" @selected="pick" />
    <span v-if="file"> {{ file.name }}</span>
    <span v-if="operationId"> ou instantane de l'operation <code>{{ operationId }}</code></span>
  </p>
  <p v-if="busy">Traitement...</p>
  <div v-if="error" class="error" data-test="import-error">
    {{ error }}
    <ul v-if="issues.length"><li v-for="i in issues" :key="i.path + i.code">{{ i.path }} : {{ i.message }}</li></ul>
  </div>
  <p v-if="banner" class="error" data-test="stale-banner">{{ banner }}</p>
  <template v-if="preview">
    <p>
      <strong>{{ preview.document.sourceName }}</strong> ({{ preview.document.engine }}) -
      type {{ preview.document.kind }} -
      schemas {{ preview.document.schemas.join(', ') }} - {{ preview.document.objectCount }} objet(s)
      <span v-if="!preview.document.complete" class="badge warn">incomplet : aucun retrait</span>
    </p>
    <ul v-if="preview.warnings.length"><li v-for="w in preview.warnings" :key="w">{{ w }}</li></ul>
    <SourceResolution v-if="preview.status === 'source-resolution-required'" :preview="preview" @resolve="load" />
    <template v-else-if="preview.diff">
      <p>Cible : {{ preview.target?.displayName }} ({{ preview.target?.match }})</p>
      <DiffTable :diff="preview.diff" :preview-id="preview.previewId!" />
      <RetirementSummary :preview="preview" />
      <RenameMappingPanel v-if="preview.document.kind === 'technical-snapshot'"
        :preview="preview" @mapped="preview = $event" />
      <ConflictsTable v-if="preview.annotations?.conflicts || preview.relations?.conflicts"
        :preview-id="preview.previewId!" @resolved="p => preview = p" />
      <p v-if="preview.document.kind === 'enriched-dictionary'">
        Annotations : {{ preview.annotations?.added ?? 0 }} ajoutee(s),
        {{ preview.annotations?.unchanged ?? 0 }} inchangee(s), {{ preview.annotations?.conflicts ?? 0 }} conflit(s).
        Relations : {{ preview.relations?.added ?? 0 }} ajoutee(s),
        {{ preview.relations?.unchanged ?? 0 }} inchangee(s), {{ preview.relations?.conflicts ?? 0 }} conflit(s).
      </p>
      <button v-if="!confirming" :disabled="busy" data-test="apply" @click="confirming = true">Appliquer</button>
      <div v-else>
        <p>Confirmer {{ replacementCount() }} remplacement(s) d'annotation ?</p>
        <button :disabled="busy" data-test="confirm-apply" @click="apply">Confirmer l'application</button>
        <button :disabled="busy" @click="confirming = false">Annuler</button>
      </div>
      <button :disabled="busy" @click="discard">Abandonner</button>
    </template>
  </template>
  <p v-if="result" class="ok" data-test="import-result">
    Import {{ result.result === 'no-changes' ? 'sans changement' : 'applique' }} :
    {{ result.counts.added }} ajoute(s), {{ result.counts.modified }} modifie(s), {{ result.counts.retired }} retire(s),
    {{ result.counts.reactivated }} reactive(s).
    {{ result.counts.renamed }} renomme(s).
    {{ result.counts.relationsOrphaned }} relation(s) orpheline(s),
    {{ result.counts.relationsRevalidated }} revalidee(s).
    <RouterLink :to="{ path: '/catalog', query: { sourceId: result.sourceId } }">Voir le catalogue</RouterLink>
  </p>
</template>
