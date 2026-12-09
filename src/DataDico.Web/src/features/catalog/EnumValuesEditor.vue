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
  <section>
    <p><strong>Valeurs et libelles ({{ model.length }}/500)</strong></p>
    <p><strong>Ne saisissez ni donnees personnelles ni secrets dans les valeurs et libelles.</strong></p>
    <div v-for="(item, i) in model" :key="i" class="enum-row">
      <input v-model="item.value" maxlength="200" placeholder="Valeur" :aria-label="`Valeur ${i + 1}`" />
      <input v-model="item.label" maxlength="500" placeholder="Libelle" :aria-label="`Libelle ${i + 1}`" />
      <button type="button" aria-label="Monter" @click="move(i, -1)">↑</button>
      <button type="button" aria-label="Descendre" @click="move(i, 1)">↓</button>
      <button type="button" aria-label="Supprimer" @click="model.splice(i, 1)">×</button>
    </div>
    <button type="button" :disabled="model.length >= 500" @click="model.push({ value: '', label: '' })">Ajouter</button>
    <p v-if="duplicate !== undefined" class="error">Valeur dupliquee : {{ duplicate }}</p>
  </section>
</template>
