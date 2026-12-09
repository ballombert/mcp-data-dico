<script setup lang="ts">
import type { Preview } from '../../api/types'
import DriftDetails from '../sync/DriftDetails.vue'
defineProps<{ diff: NonNullable<Preview['diff']>; previewId: string }>()
const labels: Record<string, string> = { added: 'ajoute', modified: 'modifie', retired: 'retire',
  reactivated: 'reactive', renamed: 'renomme' }
</script>

<template>
  <p data-test="diff-counts">
    {{ diff.added }} ajoute(s), {{ diff.modified }} modifie(s), {{ diff.retired }} retire(s),
    {{ diff.reactivated }} reactive(s), {{ diff.renamed ?? 0 }} renomme(s), {{ diff.unchanged }} inchange(s)
  </p>
  <table v-if="diff.items.length">
    <thead><tr><th>Changement</th><th>Objet</th><th>Type</th><th>Details</th></tr></thead>
    <tbody>
      <tr v-for="i in diff.items" :key="`${i.schema}.${i.name}`">
        <td>{{ labels[i.change] ?? i.change }}</td>
        <td>
          <span v-if="i.from">{{ i.from.schema }}.{{ i.from.name }} → </span>{{ i.schema }}.{{ i.name }}
        </td>
        <td>{{ i.kind }}</td>
        <td>
          <span v-if="i.columns">colonnes : {{ i.columns.kept }} conservee(s), {{ i.columns.added }} ajoutee(s),
            {{ i.columns.retired }} retiree(s).</span>
          <div v-for="d in i.details" :key="d">{{ d }}</div>
        </td>
      </tr>
    </tbody>
  </table>
  <p v-if="diff.truncated"><small>Liste tronquee : seuls les premiers changements sont affiches.</small></p>
  <DriftDetails v-if="diff.modified" :preview-id="previewId" />
</template>
