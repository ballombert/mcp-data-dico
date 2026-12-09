<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, useId } from 'vue'

const props = defineProps<{
  label: string
  modelValue: string
  options?: { value: string; label: string }[]
  disabled?: boolean
}>()
const emit = defineEmits<{ apply: [value: string] }>()
const id = useId()
const root = ref<HTMLElement>()
const trigger = ref<HTMLButtonElement>()
const input = ref<HTMLInputElement | HTMLSelectElement>()
const open = ref(false)
const draft = ref('')
const activeLabel = computed(() => props.options?.find(option => option.value === props.modelValue)?.label ?? props.modelValue)

async function show() {
  if (open.value) {
    close()
    return
  }
  draft.value = props.modelValue
  open.value = true
  await nextTick()
  input.value?.focus()
}

function close(restoreFocus = false) {
  open.value = false
  if (restoreFocus) trigger.value?.focus()
}

function apply(value: string) {
  close(true)
  if (value !== props.modelValue) emit('apply', value)
}

function clickOutside(event: MouseEvent) {
  if (open.value && !root.value?.contains(event.target as Node)) close()
}

onMounted(() => document.addEventListener('click', clickOutside))
onBeforeUnmount(() => document.removeEventListener('click', clickOutside))
</script>

<template>
  <div ref="root" class="filter">
    <button ref="trigger" type="button" :disabled="disabled" :aria-expanded="open"
      :aria-controls="open ? id : undefined" :aria-label="`Filtrer ${label}${modelValue ? ` : ${activeLabel}` : ''}`"
      @click="show">Filtrer<span v-if="modelValue" aria-hidden="true"> ●</span></button>
    <span v-if="modelValue" class="active">Filtre : {{ activeLabel }}</span>
    <form v-if="open" :id="id" class="popup" :aria-label="`Filtrer ${label}`"
      @submit.prevent="apply(draft)" @keydown.esc.stop.prevent="close(true)">
      <label :for="`${id}-input`">{{ label }}</label>
      <select v-if="options" :id="`${id}-input`" ref="input" v-model="draft">
        <option value="">Tous</option>
        <option v-for="option in options" :key="option.value" :value="option.value">{{ option.label }}</option>
      </select>
      <input v-else :id="`${id}-input`" ref="input" v-model="draft" type="search" maxlength="200" />
      <div class="actions">
        <button type="submit">Appliquer</button>
        <button type="button" @click="apply('')">Effacer</button>
        <button type="button" @click="close(true)">Annuler</button>
      </div>
    </form>
  </div>
</template>

<style scoped>
.filter { display: inline-block; font-weight: normal; }
.active { display: block; overflow-wrap: anywhere; }
.popup { min-width: 15rem; padding: .75rem; background: white; color: #222; border: 1px solid #777; box-shadow: 0 2px 6px #0003; text-align: left; }
.popup label, .popup input, .popup select { display: block; width: 100%; }
.actions { display: flex; gap: .3rem; margin-top: .5rem; }
</style>
