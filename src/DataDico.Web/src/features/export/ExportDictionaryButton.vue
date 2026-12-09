<script setup lang="ts">
import { ref } from 'vue'

const props = defineProps<{ sourceId: string }>()
const busy = ref(false)
const error = ref('')

async function download() {
  busy.value = true
  error.value = ''
  try {
    const response = await fetch(`/api/sources/${props.sourceId}/dictionary`, {
      headers: { 'X-DataDico-Request': '1' },
    })
    if (!response.ok) throw new Error(`Export impossible (${response.status})`)
    const blob = await response.blob()
    const disposition = response.headers.get('content-disposition')
    const filename = /filename="([^"]+)"/.exec(disposition ?? '')?.[1] ?? 'datadico-dictionary.json'
    const url = URL.createObjectURL(blob)
    const link = document.createElement('a')
    link.href = url
    link.download = filename
    link.click()
    URL.revokeObjectURL(url)
  } catch (e) {
    error.value = e instanceof Error ? e.message : 'Export impossible'
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <button :disabled="busy" @click="download">Exporter le dictionnaire enrichi</button>
  <span v-if="error" class="error">{{ error }}</span>
</template>
