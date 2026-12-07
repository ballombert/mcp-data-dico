<script setup lang="ts">
import { ref } from 'vue'
import type { Preview } from '../../api/types'
import type { Resolution } from './importApi'

const props = defineProps<{ preview: Preview }>()
const emit = defineEmits<{ resolve: [Resolution] }>()
const target = ref(props.preview.candidates[0]?.id ?? '')
</script>

<template>
  <div data-test="source-resolution">
    <p>
      Aucune source connue ne correspond a la cle <code>{{ preview.document.sourceKey }}</code>
      ({{ preview.document.engine }}). Choisissez :
    </p>
    <button @click="emit('resolve', { resolution: 'create' })">Creer la source « {{ preview.document.sourceName }} »</button>
    <template v-if="preview.candidates.length">
      ou associer a
      <select v-model="target">
        <option v-for="c in preview.candidates" :key="c.id" :value="c.id">{{ c.displayName }}{{ c.database ? ` (${c.database})` : '' }}</option>
      </select>
      <button @click="emit('resolve', { resolution: 'associate', targetSourceId: target })">Associer</button>
    </template>
  </div>
</template>
