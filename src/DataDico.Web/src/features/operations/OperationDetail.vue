<script setup lang="ts">
import { onMounted, onUnmounted, ref } from 'vue'
import { describe } from '../../api/client'
import type { Operation } from '../../api/types'
import { isActive, operationsApi } from './operationsApi'

const props = defineProps<{ id: string }>()
const op = ref<Operation | null>(null)
const error = ref('')
let timer: ReturnType<typeof setTimeout> | undefined

async function refresh() {
  try {
    op.value = await operationsApi.get(props.id)
    error.value = ''
  } catch (e) {
    error.value = describe(e)
  }
  if (op.value && isActive(op.value)) timer = setTimeout(refresh, 1000)
}

async function cancel() {
  try {
    await operationsApi.cancel(props.id)
  } catch (e) {
    error.value = describe(e)
  }
  clearTimeout(timer)
  await refresh()
}

onMounted(refresh)
onUnmounted(() => clearTimeout(timer))
</script>

<template>
  <h1>Operation</h1>
  <p class="error">{{ error }}</p>
  <div v-if="op" data-test="operation">
    <p>
      <strong>{{ op.sourceName }}</strong> - etat : <span data-test="state">{{ op.state }}</span>
      <span v-if="op.step"> (etape {{ op.step }})</span>
      <span v-if="op.snapshotComplete === false" class="badge warn" data-test="incomplete">incomplet</span>
    </p>
    <p>{{ op.counters.objects }} objet(s), {{ op.counters.columns }} colonne(s)</p>
    <ul v-if="op.warnings.length"><li v-for="w in op.warnings" :key="w">{{ w }}</li></ul>
    <p v-if="op.error" class="error" data-test="op-error">
      {{ op.error.message }} [{{ op.error.code }}]<span v-if="op.error.step"> a l'etape {{ op.error.step }}</span>
      <span v-if="op.error.providerErrorCode"> (code {{ op.error.providerErrorCode }})</span>
    </p>
    <p><small>Correlation : {{ op.correlationId }}</small></p>
    <button v-if="isActive(op)" @click="cancel">Annuler</button>
    <template v-if="op.snapshotAvailable">
      <a :href="operationsApi.snapshotUrl(op.id)" download data-test="download"><button>Telecharger le JSON</button></a>
      <RouterLink :to="{ path: '/import', query: { operation: op.id } }"><button>Importer dans le catalogue</button></RouterLink>
    </template>
  </div>
</template>
