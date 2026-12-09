<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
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
const saving = ref(false)
const isOpen = ref(true)
const statusLabel = computed(() => status.value === 'documented' ? 'Documentée' : status.value === 'cleared' ? 'Description effacée' : 'À documenter')
const statusColor = computed(() => status.value === 'documented' ? 'success' : status.value === 'cleared' ? 'secondary' : 'warning')

watch(isOpen, (open) => {
  if (!open) emit('close')
})

function markDocumented(value: string) {
  if (value) status.value = 'documented'
}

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
  if (saving.value) return
  error.value = ''
  try {
    const values = enumValues.value.map(x => ({ value: x.value, label: x.label }))
    if (new Set(values.map(x => x.value)).size !== values.length) {
      error.value = 'Les valeurs doivent etre uniques.'
      return
    }
    saving.value = true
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
  } finally {
    saving.value = false
  }
}

onMounted(load)
</script>

<template>
  <v-dialog v-model="isOpen" max-width="760" scrollable>
    <v-card rounded="lg">
      <v-card-item>
        <div class="annotation-dialog__heading">
          <div>
            <v-card-title>Annoter la colonne</v-card-title>
            <v-card-subtitle class="annotation-dialog__column">{{ columnName }}</v-card-subtitle>
          </div>
          <v-chip :color="statusColor" size="small" variant="tonal">{{ statusLabel }}</v-chip>
          <v-btn aria-label="Fermer la fenêtre" icon="mdi-close" variant="text" @click="emit('close')" />
        </div>
      </v-card-item>
      <v-divider />
      <v-card-text class="annotation-dialog__body">
        <v-alert density="compact" icon="mdi-shield-lock-outline" type="info" variant="tonal">
          N’incluez pas de données personnelles ni de secrets.
        </v-alert>
        <v-alert v-if="nativeComment" class="annotation-native-comment" density="compact" icon="mdi-database-outline" type="info" variant="outlined">
          <strong>Commentaire natif de la source</strong>
          <div>{{ nativeComment }}</div>
        </v-alert>
        <v-textarea
          v-model="description"
          auto-grow
          counter="4000"
          hint="Décrivez le contenu et l’usage métier de cette colonne."
          label="Description"
          maxlength="4000"
          persistent-hint
          rows="4"
          variant="outlined"
          density="comfortable"
          @update:model-value="markDocumented"
        />
        <v-checkbox v-model="sensitive" color="warning" hide-details label="Cette colonne contient des données sensibles" />
        <EnumValuesEditor v-model="enumValues" />
        <v-alert v-if="conflictVersion" class="annotation-feedback" density="compact" type="warning" variant="tonal">
          La version a changé ({{ conflictVersion }}). Rechargez les données avant de réessayer.
          <v-btn class="ml-2" size="small" variant="text" @click="load">Recharger</v-btn>
        </v-alert>
        <v-alert v-if="error" class="annotation-feedback" density="compact" type="error" variant="tonal">{{ error }}</v-alert>
      </v-card-text>
      <v-divider />
      <v-card-actions class="annotation-dialog__actions">
        <v-btn color="secondary" variant="text" @click="status = 'cleared'; description = ''">Effacer la description</v-btn>
        <v-spacer />
        <v-btn variant="text" @click="emit('close')">Annuler</v-btn>
        <v-btn color="primary" :loading="saving" :disabled="saving" prepend-icon="mdi-content-save-outline" variant="flat" @click="save">
          Enregistrer
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>
