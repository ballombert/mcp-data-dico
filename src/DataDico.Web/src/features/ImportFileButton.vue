<script setup lang="ts">
import { ref } from 'vue'

withDefaults(defineProps<{ disabled?: boolean }>(), { disabled: false })
const emit = defineEmits<{ selected: [file: File] }>()
const input = ref<HTMLInputElement | null>(null)

function selectFile(event: Event) {
  const element = event.target as HTMLInputElement
  const file = element.files?.[0]
  element.value = ''
  if (file) emit('selected', file)
}
</script>

<template>
  <v-btn :disabled="disabled" prepend-icon="mdi-upload" variant="tonal" @click="input?.click()">
    Importer JSON
  </v-btn>
  <input ref="input" type="file" accept="application/json,.json" hidden @change="selectFile" />
</template>
