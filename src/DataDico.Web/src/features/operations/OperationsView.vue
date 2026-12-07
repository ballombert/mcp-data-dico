<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { describe } from '../../api/client'
import type { Operation } from '../../api/types'
import { operationsApi } from './operationsApi'

const ops = ref<Operation[]>([])
const error = ref('')
onMounted(async () => {
  try {
    ops.value = await operationsApi.list()
  } catch (e) {
    error.value = describe(e)
  }
})
</script>

<template>
  <h1>Operations</h1>
  <p class="error">{{ error }}</p>
  <p v-if="ops.length === 0">Aucune operation depuis le demarrage.</p>
  <table v-else>
    <thead><tr><th>Debut</th><th>Source</th><th>Etat</th><th>Objets</th></tr></thead>
    <tbody>
      <tr v-for="op in ops" :key="op.id">
        <td><RouterLink :to="`/operations/${op.id}`">{{ new Date(op.startedAt).toLocaleString() }}</RouterLink></td>
        <td>{{ op.sourceName }}</td>
        <td>{{ op.state }} <span v-if="op.snapshotComplete === false" class="badge warn">incomplet</span></td>
        <td>{{ op.counters.objects }}</td>
      </tr>
    </tbody>
  </table>
</template>
