<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { ApiError, describe } from '../../api/client'
import type { ColumnAnnotation } from '../../api/types'
import { annotationsApi } from './annotationsApi'
import EnumValuesEditor from './EnumValuesEditor.vue'

const props = defineProps<{ columnId: number; columnName: string; nativeComment?: string | null }>()
const emit = defineEmits<{ close: []; saved: [] }>()
const status = ref<ColumnAnnotation['descriptionStatus']>('undocumented')
const description = ref('')
const sensitive = ref(false)
const enumValues = ref<{ value: string; label: string }[]>([])
const etag = ref('')
const error = ref('')
const conflictVersion = ref<number>()

async function load() {
  error.value = ''
  conflictVersion.value = undefined
  try {
    const response = await annotationsApi.get<ColumnAnnotation>('column', props.columnId)
    etag.value = response.etag ?? ''
    status.value = response.data.annotation.descriptionStatus
    description.value = response.data.annotation.description ?? ''
    sensitive.value = response.data.annotation.isSensitive
    enumValues.value = response.data.annotation.enumValues.map((x: ColumnAnnotation['enumValues'][number]) => ({ ...x }))
  } catch (e) { error.value = describe(e) }
}

async function save() {
  error.value = ''
  try {
    const values = enumValues.value.map(x => ({ value: x.value, label: x.label }))
    if (new Set(values.map(x => x.value)).size !== values.length) {
      error.value = 'Les valeurs doivent etre uniques.'
      return
    }
    const response = await annotationsApi.put<ColumnAnnotation>('column', props.columnId, {
      descriptionStatus: status.value,
      description: status.value === 'documented' ? description.value : null,
      isSensitive: sensitive.value,
      enumValues: values,
    }, etag.value)
    etag.value = response.etag ?? ''
    emit('saved')
  } catch (e) {
    if (e instanceof ApiError && e.status === 409) conflictVersion.value = e.currentVersion
    error.value = describe(e)
  }
}

onMounted(load)
</script>

<template>
  <dialog open>
    <h2>Annotation de {{ columnName }}</h2>
    <p v-if="nativeComment"><em>Commentaire natif (source) :</em> {{ nativeComment }}</p>
    <label>Description
      <textarea v-model="description" maxlength="4000" @input="description && (status = 'documented')" />
    </label>
    <button type="button" @click="status = 'cleared'; description = ''">Effacer la description</button>
    <label><input v-model="sensitive" type="checkbox" /> Sensible</label>
    <EnumValuesEditor v-model="enumValues" />
    <p v-if="conflictVersion" class="error">
      Version courante : {{ conflictVersion }}. <button type="button" @click="load">Recharger</button>
    </p>
    <p class="error">{{ error }}</p>
    <button type="button" @click="save">Enregistrer</button>
    <button type="button" @click="emit('close')">Fermer</button>
  </dialog>
</template>
