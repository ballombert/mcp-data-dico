<script setup lang="ts">
import { computed } from 'vue'

const props = defineProps<{ modelValue: number; total: number; label: string }>()
const emit = defineEmits<{ 'update:modelValue': [value: number] }>()
const pages = computed(() => Math.max(1, Math.ceil(props.total / 25)))
</script>

<template>
  <nav :aria-label="`Pagination ${label}`">
    <button type="button" :disabled="modelValue <= 1" @click="emit('update:modelValue', modelValue - 1)">Precedent</button>
    <span aria-live="polite"> Page {{ modelValue }} / {{ pages }} (25 lignes par page) </span>
    <button type="button" :disabled="modelValue >= pages" @click="emit('update:modelValue', modelValue + 1)">Suivant</button>
  </nav>
</template>
