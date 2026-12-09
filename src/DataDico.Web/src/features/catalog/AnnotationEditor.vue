<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { ApiError, describe } from '../../api/client'
import type { DescriptionAnnotation, ObjectAnnotation } from '../../api/types'
import { annotationsApi, type AnnotationType } from './annotationsApi'
import { domainsApi, type Domain } from '../domains/domainsApi'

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
const domains = ref<Domain[]>([])
const selectedDomainIds = ref<string[]>([])
const isObject = computed(() => props.type === 'object')
const allDomains = computed(() => {
  const rows: Domain[] = []
  const visit = (domain: Domain) => {
    rows.push(domain)
    domain.children.forEach(visit)
  }
  domains.value.forEach(visit)
  return rows
})
const statusLabel = computed(() => ({
  undocumented: 'À documenter',
  documented: 'Documentée',
  cleared: 'Description effacée',
}[form.descriptionStatus]))
const statusColor = computed(() => ({
  undocumented: 'warning',
  documented: 'success',
  cleared: 'secondary',
}[form.descriptionStatus]))

async function load() {
  error.value = ''
  conflictVersion.value = undefined
  try {
    domains.value = await domainsApi.list()
    const response = await annotationsApi.get<DescriptionAnnotation | ObjectAnnotation>(props.type, props.id)
    etag.value = response.etag ?? ''
    form.descriptionStatus = response.data.annotation.descriptionStatus
    form.description = response.data.annotation.description ?? ''
    if ('domain' in response.data.annotation) {
      form.domain = response.data.annotation.domain ?? ''
      form.isIgnored = response.data.annotation.isIgnored
      selectedDomainIds.value = await domainsApi.objectDomains(Number(props.id))
    }
  } catch (e) {
    error.value = describe(e)
  }
}

function clearDescription() {
  form.descriptionStatus = 'cleared'
  form.description = ''
}

function markDocumented(value: string) {
  if (value) form.descriptionStatus = 'documented'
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
    if (isObject.value) {
      const nextVersion = Number((response.etag ?? '').replaceAll('"', ''))
      await domainsApi.assignObject(selectedDomainIds.value, Number(props.id), nextVersion)
    }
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
  <v-card class="annotation-card" variant="outlined" rounded="lg">
    <v-card-item>
      <div class="annotation-card__heading">
        <div>
          <v-card-title>Description et domaine métier</v-card-title>
          <v-card-subtitle>Décrivez le sens fonctionnel de cet objet pour les équipes.</v-card-subtitle>
        </div>
        <v-chip :color="statusColor" size="small" variant="tonal">{{ statusLabel }}</v-chip>
      </div>
    </v-card-item>

    <v-card-text class="annotation-card__body">
      <v-alert class="annotation-notice" density="compact" icon="mdi-shield-lock-outline" type="info" variant="tonal">
        N’incluez pas de données personnelles ni de secrets.
      </v-alert>
      <v-alert v-if="nativeComment" class="annotation-native-comment" density="compact" icon="mdi-database-outline" type="info" variant="outlined">
        <strong>Commentaire natif de la source</strong>
        <div>{{ nativeComment }}</div>
      </v-alert>

      <v-textarea
        v-model="form.description"
        auto-grow
        counter="4000"
        hint="Expliquez à quoi sert cet objet et ce que ses données représentent."
        label="Description"
        maxlength="4000"
        persistent-hint
        rows="4"
        variant="outlined"
        density="comfortable"
        @update:model-value="markDocumented"
      />

      <div v-if="isObject" class="annotation-card__metadata">
        <v-select
          v-model="selectedDomainIds"
          :items="allDomains"
          item-title="name"
          item-value="id"
          chips
          multiple
          hint="Sélectionnez un ou plusieurs domaines"
          label="Domaines métier"
          persistent-hint
          variant="outlined"
          density="comfortable"
        />
        <v-switch
          v-model="form.isIgnored"
          color="primary"
          hide-details
          label="Exclure des outils MCP"
        />
        <p class="annotation-card__hint">L’objet restera dans le catalogue, mais ne sera pas exposé par les outils MCP à partir de R3.</p>
      </div>

      <v-alert v-if="conflictVersion" class="annotation-feedback" density="compact" type="warning" variant="tonal">
        La version a changé ({{ conflictVersion }}). Rechargez les données avant de réessayer.
        <v-btn class="ml-2" size="small" variant="text" @click="load">Recharger</v-btn>
      </v-alert>
      <v-alert v-if="error" class="annotation-feedback" density="compact" type="error" variant="tonal">{{ error }}</v-alert>
    </v-card-text>

    <v-divider />
    <v-card-actions class="annotation-card__actions">
      <v-btn color="primary" :disabled="saving" prepend-icon="mdi-content-save-outline" variant="flat" @click="save">
        Enregistrer
      </v-btn>
      <v-btn color="secondary" prepend-icon="mdi-eraser" variant="text" @click="clearDescription">
        Effacer la description
      </v-btn>
    </v-card-actions>
  </v-card>
</template>
