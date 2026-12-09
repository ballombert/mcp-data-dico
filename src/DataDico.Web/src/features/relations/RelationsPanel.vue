<script setup lang="ts">
import { ref, watch } from 'vue'
import { ApiError, describe } from '../../api/client'
import type { BusinessRelation, CatalogObject } from '../../api/types'
import RelationForm from './RelationForm.vue'
import { relationsApi } from './relationsApi'

const props = defineProps<{ object: CatalogObject }>()
const relations = ref<BusinessRelation[]>([])
const editing = ref<BusinessRelation | null | undefined>(undefined)
const error = ref('')
const deleting = ref<string>()

async function load() {
  error.value = ''
  try { relations.value = (await relationsApi.list({ objectId: props.object.id, status: 'all', pageSize: 100 })).items }
  catch (e) { error.value = describe(e) }
}

async function remove(relation: BusinessRelation) {
  deleting.value = ''
  try {
    const current = await relationsApi.get(relation.id)
    await relationsApi.delete(relation.id, current.etag ?? `"${relation.version}"`)
    await load()
  } catch (e) {
    error.value = describe(e)
    if (e instanceof ApiError && e.status === 409) deleting.value = relation.id
  }
}

watch(() => props.object.id, load, { immediate: true })
</script>

<template>
  <section>
    <h2>Relations metier</h2>
    <button type="button" @click="editing = null">Ajouter une relation</button>
    <ul class="relations">
      <li v-for="relation in relations" :key="relation.id">
        <strong>{{ relation.name || relation.key }}</strong>
        <span v-if="relation.status === 'orphaned'" class="badge warn">Orpheline</span>
        <p>
          <RouterLink :to="`/catalog/objects/${relation.from.objectId}`">{{ relation.from.qualifiedName }}</RouterLink>
          &rarr;
          <RouterLink :to="`/catalog/objects/${relation.to.objectId}`">{{ relation.to.qualifiedName }}</RouterLink>
        </p>
        <p>{{ relation.description }}</p>
        <ul>
          <li v-for="pair in relation.columnPairs" :key="pair.ordinal">
            {{ pair.ordinal }}. {{ pair.from.name }} &rarr; {{ pair.to.name }}
          </li>
        </ul>
        <ul v-if="relation.orphanReasons.length">
          <li v-for="reason in relation.orphanReasons" :key="reason" class="error">{{ reason }}</li>
        </ul>
        <button type="button" @click="editing = relation">Modifier</button>
        <button type="button" @click="remove(relation)">Supprimer</button>
        <p v-if="deleting === relation.id" class="error">Conflit de version.
          <button type="button" @click="load">Recharger</button>
        </p>
      </li>
      <li v-if="!relations.length">Aucune.</li>
    </ul>
    <RelationForm v-if="editing !== undefined" :source-id="object.sourceId" :from-object-id="object.id"
      :relation="editing" @cancel="editing = undefined" @saved="editing = undefined; load()" />
    <p class="error">{{ error }}</p>
  </section>
</template>
