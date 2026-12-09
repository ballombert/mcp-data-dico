<script setup lang="ts">
import { ref } from 'vue'

const props = defineProps<{ label: string; active: boolean }>()
const emit = defineEmits<{ apply: []; clear: [] }>()
const open = ref(false)

function apply() {
  open.value = false
  emit('apply')
}

function clear() {
  emit('clear')
  apply()
}
</script>

<template>
  <v-menu v-model="open" :close-on-content-click="false" location="bottom end">
    <template #activator="{ props: activatorProps }">
      <v-btn
        v-bind="activatorProps"
        class="table-column-filter-menu__trigger"
        :aria-label="`Filtrer ${props.label}`"
        :title="`Filtrer ${props.label}`"
        :color="active ? 'primary' : undefined"
        icon="mdi-filter-variant"
        size="small"
        variant="text"
        @click.stop
        @keydown.stop
      />
    </template>
    <v-card class="table-column-filter-menu" min-width="280" @keydown.esc.stop="open = false">
      <v-card-title>Filtrer {{ props.label }}</v-card-title>
      <v-card-text><slot /></v-card-text>
      <v-card-actions>
        <v-btn size="small" variant="text" @click="clear">Effacer</v-btn>
        <v-spacer />
        <v-btn class="catalog-filter-menu__apply" color="primary" size="small" variant="flat" @click="apply">
          Appliquer
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-menu>
</template>

<style scoped>
.table-column-filter-menu {
  border: 1px solid var(--color-border);
  box-shadow: var(--shadow-card);
}

.table-column-filter-menu :deep(.v-card-title) {
  padding: 1rem 1rem 0.35rem;
  font-size: 0.95rem;
  font-weight: 650;
}

.table-column-filter-menu :deep(.v-card-text) {
  display: grid;
  gap: 0.5rem;
  padding: 0.5rem 1rem 0.75rem;
}

.table-column-filter-menu :deep(.v-card-actions) {
  padding: 0.35rem 0.75rem 0.75rem;
}
</style>
