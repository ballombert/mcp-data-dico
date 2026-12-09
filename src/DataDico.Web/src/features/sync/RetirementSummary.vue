<script setup lang="ts">
import { computed } from 'vue'
import type { Preview } from '../../api/types'

const props = defineProps<{ preview: Preview }>()
const emptiedSchemas = computed(() => props.preview.retirement.warnings
  .filter(warning => warning.startsWith('schema-emptied:'))
  .map(warning => warning.substring('schema-emptied:'.length)))
</script>

<template>
  <section v-if="!preview.retirement.applied || preview.diff?.retired || preview.diff?.reactivated || preview.relations.impacted.length"
    data-test="retirement-summary">
    <h2>Retraits et reapparitions</h2>
    <div v-if="!preview.retirement.applied" class="warning" data-test="retirement-blocked">
      <strong v-if="preview.retirement.reason === 'incomplete-snapshot'">Aucun retrait : instantane incomplet</strong>
      <strong v-else>Aucun retrait : dictionnaire enrichi</strong>
      <p v-if="preview.retirement.absentNotRetired">
        {{ preview.retirement.absentNotRetired }} objet(s) absent(s) ne seront pas retires.
      </p>
      <ul v-if="preview.retirement.warnings.length">
        <li v-for="warning in preview.retirement.warnings" :key="warning">{{ warning }}</li>
      </ul>
    </div>
    <div v-for="schema in emptiedSchemas" :key="schema" class="error" data-test="schema-emptied">
      Attention : le schema {{ schema }} du perimetre est vide dans cet instantane complet.
    </div>
    <ul>
      <li v-for="item in preview.diff?.items.filter(i => i.change === 'retired') ?? []" :key="`${item.schema}.${item.name}`">
        {{ item.schema }}.{{ item.name }} sera retire
        <span v-if="item.annotated" class="badge">Annote</span>
        <span v-if="item.relationCount">({{ item.relationCount }} relation(s) impactee(s))</span>
      </li>
      <li v-for="item in preview.diff?.items.filter(i => i.change === 'reactivated') ?? []" :key="`${item.schema}.${item.name}`">
        {{ item.schema }}.{{ item.name }} sera reactive
        <span v-if="item.annotated" class="badge">Annote</span>
        <span v-if="item.relationCount">({{ item.relationCount }} relation(s) impactee(s))</span>
      </li>
    </ul>
    <ul v-if="preview.relations.impacted.length">
      <li v-for="relation in preview.relations.impacted" :key="relation.id">
        {{ relation.name || relation.key }} :
        <strong>{{ relation.before === 'valid' ? 'devient orpheline' : 'sera revalidee' }}</strong>
      </li>
    </ul>
    <p v-if="preview.retirement.applied && preview.retirement.absentNotRetired">
      {{ preview.retirement.absentNotRetired }} objet(s) absent(s) ne seront pas retires.
    </p>
  </section>
</template>
