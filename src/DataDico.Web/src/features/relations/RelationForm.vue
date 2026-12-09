<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { ApiError, describe } from '../../api/client'
import type { BusinessRelation, CatalogObject, RelationInput } from '../../api/types'
import { catalogApi } from '../catalog/catalogApi'
import { relationsApi } from './relationsApi'

const props = defineProps<{ sourceId: string; fromObjectId: number; relation?: BusinessRelation | null }>()
const emit = defineEmits<{ saved: []; cancel: [] }>()
const form = ref({ fromObjectId: props.fromObjectId, toObjectId: 0, name: '', description: '' })
const pairs = ref<{ fromColumnId: number; toColumnId: number }[]>([{ fromColumnId: 0, toColumnId: 0 }])
const fromObject = ref<CatalogObject>()
const toObject = ref<CatalogObject>()
const query = ref('')
const targets = ref<Awaited<ReturnType<typeof catalogApi.search>>['items']>([])
const etag = ref('')
const error = ref('')
const fieldErrors = ref<Record<string, string>>({})
const conflict = ref(false)
const saving = ref(false)
const fromColumns = computed(() => fromObject.value?.columns ?? [])
const toColumns = computed(() => toObject.value?.columns ?? [])

async function load() {
  error.value = ''
  const relation = props.relation
  if (relation) {
    const loaded = await relationsApi.get(relation.id)
    etag.value = loaded.etag ?? `"${relation.version}"`
    form.value = { fromObjectId: relation.from.objectId, toObjectId: relation.to.objectId,
      name: relation.name ?? '', description: relation.description }
    pairs.value = relation.columnPairs.map(p => ({ fromColumnId: p.from.columnId, toColumnId: p.to.columnId }))
  } else {
    form.value.fromObjectId = props.fromObjectId
    pairs.value = [{ fromColumnId: 0, toColumnId: 0 }]
  }
  fromObject.value = await catalogApi.object(form.value.fromObjectId)
  if (form.value.toObjectId) toObject.value = await catalogApi.object(form.value.toObjectId)
  await search()
}

async function search() {
  try {
    const result = await catalogApi.search({ q: query.value || undefined, sourceId: props.sourceId, page: 1, pageSize: 100 })
    targets.value = result.items
  } catch (e) { error.value = describe(e) }
}

async function chooseTarget(id: number) {
  form.value.toObjectId = id
  toObject.value = await catalogApi.object(id)
}

function move(index: number, delta: number) {
  const next = index + delta
  if (next < 0 || next >= pairs.value.length) return
  ;[pairs.value[index], pairs.value[next]] = [pairs.value[next]!, pairs.value[index]!]
}

async function save() {
  error.value = ''
  fieldErrors.value = {}
  conflict.value = false
  const body: RelationInput = {
    ...form.value, name: form.value.name.trim() || null,
    description: form.value.description,
    columnPairs: pairs.value.map(p => ({ fromColumnId: p.fromColumnId, toColumnId: p.toColumnId })),
  }
  saving.value = true
  try {
    if (props.relation) await relationsApi.put(props.relation.id, body, etag.value)
    else await relationsApi.create(body)
    emit('saved')
  } catch (e) {
    if (e instanceof ApiError) {
      fieldErrors.value = Object.fromEntries(e.errors.map(x => [x.path, x.message]))
      if (e.status === 409 && e.code === 'annotation-conflict') conflict.value = true
    }
    error.value = describe(e)
  } finally { saving.value = false }
}

watch(() => props.relation, load, { immediate: true })
</script>

<template>
  <form class="relation-form" @submit.prevent="save">
    <p><strong>Ne saisissez ni donnees personnelles ni secrets.</strong></p>
    <p class="object-name">Depuis {{ fromObject?.qualifiedName ?? props.fromObjectId }}</p>
    <label>Nom <input v-model="form.name" maxlength="100" /></label>
    <small v-if="fieldErrors.name" class="error">{{ fieldErrors.name }}</small>
    <label>Objet cible
      <input v-model="query" placeholder="Rechercher dans la meme source" @input="search" />
      <select v-model.number="form.toObjectId" @change="chooseTarget(form.toObjectId)">
        <option :value="0">Choisir...</option>
        <option v-for="item in targets" :key="item.id" :value="item.id">{{ item.qualifiedName }}</option>
      </select>
    </label>
    <small v-if="fieldErrors.toObjectId" class="error">{{ fieldErrors.toObjectId }}</small>
    <p v-if="toObject">Vers {{ toObject.qualifiedName }}</p>
    <h3>Paires ordonnees</h3>
    <div v-for="(pair, i) in pairs" :key="i" class="pair">
      <select v-model.number="pair.fromColumnId" aria-label="Colonne source">
        <option :value="0">Colonne source...</option>
        <option v-for="c in fromColumns" :key="c.id" :value="c.id">{{ c.name }}</option>
      </select>
      <span>&rarr;</span>
      <select v-model.number="pair.toColumnId" aria-label="Colonne cible">
        <option :value="0">Colonne cible...</option>
        <option v-for="c in toColumns" :key="c.id" :value="c.id">{{ c.name }}</option>
      </select>
      <button type="button" :disabled="i === 0" @click="move(i, -1)">Monter</button>
      <button type="button" :disabled="i === pairs.length - 1" @click="move(i, 1)">Descendre</button>
      <button type="button" :disabled="pairs.length === 1" @click="pairs.splice(i, 1)">Supprimer</button>
      <small class="error">{{ fieldErrors[`columnPairs[${i}].fromColumnId`] }}</small>
      <small class="error">{{ fieldErrors[`columnPairs[${i}].toColumnId`] }}</small>
      <small class="error">{{ fieldErrors[`columnPairs[${i}]`] }}</small>
    </div>
    <button type="button" :disabled="pairs.length >= 32"
      @click="pairs.push({ fromColumnId: 0, toColumnId: 0 })">Ajouter une paire</button>
    <small v-if="fieldErrors.columnPairs" class="error">{{ fieldErrors.columnPairs }}</small>
    <label>Description obligatoire
      <textarea v-model="form.description" required maxlength="2000" />
    </label>
    <small v-if="fieldErrors.description" class="error">{{ fieldErrors.description }}</small>
    <button type="submit" :disabled="saving">{{ relation ? 'Enregistrer' : 'Creer la relation' }}</button>
    <button type="button" @click="emit('cancel')">Annuler</button>
    <p v-if="conflict" class="error">
      La relation a change.
      <button type="button" @click="load">Recharger la version courante</button>
    </p>
    <p class="error">{{ error }}</p>
  </form>
</template>
