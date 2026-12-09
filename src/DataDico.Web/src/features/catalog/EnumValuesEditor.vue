<script setup lang="ts">
import { computed } from 'vue'

const model = defineModel<{ value: string; label: string }[]>({ required: true })
const duplicate = computed(() => {
  const values = model.value.map(x => x.value)
  return values.find((value, index) => values.indexOf(value) !== index)
})

function move(index: number, delta: number) {
  const next = index + delta
  if (next < 0 || next >= model.value.length) return
  const items = [...model.value]
  ;[items[index], items[next]] = [items[next], items[index]]
  model.value = items
}
</script>

<template>
  <section class="enum-editor">
    <div class="enum-editor__heading">
      <div>
        <h3>Valeurs d’énumération</h3>
        <p>{{ model.length }} / 500 valeurs</p>
      </div>
      <v-btn
        color="primary"
        :disabled="model.length >= 500"
        prepend-icon="mdi-plus"
        size="small"
        variant="tonal"
        @click="model.push({ value: '', label: '' })"
      >
        Ajouter
      </v-btn>
    </div>
    <div v-for="(item, i) in model" :key="i" class="enum-row">
      <v-text-field
        v-model="item.value"
        :aria-label="`Valeur ${i + 1}`"
        density="compact"
        hide-details
        label="Valeur"
        maxlength="200"
        variant="outlined"
      />
      <v-text-field
        v-model="item.label"
        :aria-label="`Libellé ${i + 1}`"
        density="compact"
        hide-details
        label="Libellé"
        maxlength="500"
        variant="outlined"
      />
      <div class="enum-row__actions">
        <v-btn icon="mdi-arrow-up" :disabled="i === 0" size="small" variant="text" aria-label="Monter" @click="move(i, -1)" />
        <v-btn icon="mdi-arrow-down" :disabled="i === model.length - 1" size="small" variant="text" aria-label="Descendre" @click="move(i, 1)" />
        <v-btn icon="mdi-delete-outline" color="error" size="small" variant="text" aria-label="Supprimer" @click="model.splice(i, 1)" />
      </div>
    </div>
    <v-alert v-if="duplicate !== undefined" density="compact" type="error" variant="tonal">
      Valeur dupliquée : {{ duplicate }}
    </v-alert>
  </section>
</template>
