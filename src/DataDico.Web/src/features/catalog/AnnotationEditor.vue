<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { ApiError, describe } from '../../api/client'
import type { DescriptionAnnotation, ObjectAnnotation } from '../../api/types'
import { annotationsApi, type AnnotationType } from './annotationsApi'

const props = defineProps<{
  type: Extract<AnnotationType, 'source' | 'object'>
  id: string | number
  nativeComment?: string | null
}>()
const emit = defineEmits<{ saved: [] }>()
const form = reactive<{ descriptionStatus: DescriptionAnnotation['descriptionStatus']; description: string; domain: string; isIgnored: boolean }>({
  descriptionStatus: 'undocumented', description: '', domain: '', isIgnored: false,
})
const etag = ref('')
const error = ref('')
const conflictVersion = ref<number>()
const saving = ref(false)
const isObject = computed(() => props.type === 'object')

async function load() {
  error.value = ''
  conflictVersion.value = undefined
  try {
    const response = await annotationsApi.get<DescriptionAnnotation | ObjectAnnotation>(props.type, props.id)
    etag.value = response.etag ?? ''
    form.descriptionStatus = response.data.annotation.descriptionStatus
    form.description = response.data.annotation.description ?? ''
    if ('domain' in response.data.annotation) {
      form.domain = response.data.annotation.domain ?? ''
      form.isIgnored = response.data.annotation.isIgnored
    }
  } catch (e) {
    error.value = describe(e)
  }
}

function clearDescription() {
  form.descriptionStatus = 'cleared'
  form.description = ''
}

async function save() {
  error.value = ''
  conflictVersion.value = undefined
  if (!etag.value) {
    error.value = 'Version de l annotation indisponible.'
    return
  }
  saving.value = true
  try {
    const common = {
      descriptionStatus: form.descriptionStatus,
      description: form.descriptionStatus === 'documented' ? form.description : null,
    }
    const annotation = isObject.value
      ? { ...common, domain: form.domain.trim() || null, isIgnored: form.isIgnored }
      : common
    const response = await annotationsApi.put(props.type, props.id, annotation, etag.value)
    etag.value = response.etag ?? ''
    emit('saved')
  } catch (e) {
    if (e instanceof ApiError && e.status === 409) conflictVersion.value = e.currentVersion
    error.value = describe(e)
  } finally {
    saving.value = false
  }
}

onMounted(load)
</script>

<template>
  <section class="annotation-editor">
    <p><strong>Ne saisissez ni donnees personnelles ni secrets.</strong></p>
    <p v-if="nativeComment"><em>Commentaire natif (source) :</em> {{ nativeComment }}</p>
    <label>Description
      <textarea v-model="form.description" maxlength="4000"
        @input="form.description && (form.descriptionStatus = 'documented')" />
    </label>
    <button type="button" @click="clearDescription">Effacer la description</button>
    <label v-if="isObject">Domaine
      <input v-model="form.domain" maxlength="100" />
    </label>
    <label v-if="isObject">
      <input v-model="form.isIgnored" type="checkbox" /> Ignorer cet objet
      <small>Exclu des outils MCP a partir de R3.</small>
    </label>
    <button type="button" :disabled="saving" @click="save">Enregistrer l'annotation</button>
    <p v-if="conflictVersion" class="error">
      Version courante : {{ conflictVersion }}.
      <button type="button" @click="load">Recharger</button>
    </p>
    <p class="error">{{ error }}</p>
  </section>
</template>
