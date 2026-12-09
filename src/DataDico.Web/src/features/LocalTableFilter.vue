<script setup lang="ts">
import { ref } from 'vue'

defineProps<{ label: string; summary?: string }>()
const open = ref(false)
const trigger = ref<HTMLButtonElement | null>(null)

function close() {
  open.value = false
  trigger.value?.focus()
}
</script>

<template>
  <div class="local-filter" @keydown.esc.stop="close">
    <button ref="trigger" type="button" :aria-expanded="open" :aria-label="`Filtrer ${label}${summary ? ` : ${summary}` : ''}`" @click="open = !open">
      Filtrer<span v-if="summary"> ({{ summary }})</span>
    </button>
    <div v-if="open" class="local-filter__popup" :aria-label="`Filtres ${label}`">
      <slot />
      <button type="button" @click="close">Fermer</button>
    </div>
  </div>
</template>

<style scoped>
.local-filter { display: inline-block; }
.local-filter__popup {
  min-width: 13rem;
  padding: .75rem;
  background: white;
  color: #222;
  border: 1px solid #777;
  box-shadow: 0 2px 6px #0003;
}
.local-filter__popup :deep(label) { display: block; margin-bottom: .5rem; }
</style>
