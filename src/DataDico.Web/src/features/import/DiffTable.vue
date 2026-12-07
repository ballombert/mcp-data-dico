<script setup lang="ts">
import type { Preview } from '../../api/types'
defineProps<{ diff: NonNullable<Preview['diff']> }>()
const labels: Record<string, string> = { added: 'ajoute', modified: 'modifie', retired: 'retire', reactivated: 'reactive' }
</script>

<template>
  <p data-test="diff-counts">
    {{ diff.added }} ajoute(s), {{ diff.modified }} modifie(s), {{ diff.retired }} retire(s),
    {{ diff.reactivated }} reactive(s), {{ diff.unchanged }} inchange(s)
  </p>
  <table v-if="diff.items.length">
    <thead><tr><th>Changement</th><th>Objet</th><th>Type</th><th>Details</th></tr></thead>
    <tbody>
      <tr v-for="i in diff.items" :key="`${i.schema}.${i.name}`">
        <td>{{ labels[i.change] ?? i.change }}</td>
        <td>{{ i.schema }}.{{ i.name }}</td>
        <td>{{ i.kind }}</td>
        <td><div v-for="d in i.details" :key="d">{{ d }}</div></td>
      </tr>
    </tbody>
  </table>
  <p v-if="diff.truncated"><small>Liste tronquee : seuls les premiers changements sont affiches.</small></p>
</template>
