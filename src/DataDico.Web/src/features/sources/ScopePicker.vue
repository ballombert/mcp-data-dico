<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { describe } from '../../api/client'
import type { SchemaInfo, Source } from '../../api/types'
import { sourcesApi } from './sourcesApi'

const props = defineProps<{ source: Source }>()
const router = useRouter()
const schemas = ref<SchemaInfo[]>([])
const selected = ref<string[]>([])
const error = ref('')
const loading = ref(true)

onMounted(async () => {
  try {
    schemas.value = (await sourcesApi.schemas(props.source.id)).schemas
  } catch (e) {
    error.value = describe(e)
  } finally {
    loading.value = false
  }
})

async function extract() {
  error.value = ''
  try {
    const op = await sourcesApi.extract(props.source.id, selected.value)
    await router.push(`/operations/${op.operationId}`)
  } catch (e) {
    error.value = describe(e)
  }
}
</script>

<template>
  <div data-test="scope-picker">
    <p v-if="loading">Chargement des schemas...</p>
    <label v-for="s in schemas" :key="s.name" style="display: block">
      <input v-model="selected" type="checkbox" :value="s.name" /> {{ s.name }}
      <span v-if="!s.completenessProven" class="badge warn" title="Droits insuffisants pour garantir un inventaire complet">completude non prouvee</span>
    </label>
    <button :disabled="selected.length === 0" @click="extract">Extraire</button>
    <span class="error">{{ error }}</span>
  </div>
</template>
