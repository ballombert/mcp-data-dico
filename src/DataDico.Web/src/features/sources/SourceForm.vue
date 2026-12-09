<script setup lang="ts">
import { reactive, ref } from 'vue'
import { describe, ApiError } from '../../api/client'
import type { Source, SourceInput } from '../../api/types'
import { sourcesApi } from './sourcesApi'

const props = defineProps<{ source?: Source }>()
const emit = defineEmits<{ saved: [Source]; cancel: [] }>()

const s = props.source
const form = reactive<SourceInput>({
  displayName: s?.displayName ?? '',
  description: s?.description ?? '',
  engine: s?.engine ?? 'mysql',
  host: s?.host ?? '',
  port: s?.port ?? null,
  database: s?.database ?? '',
  username: s?.username ?? '',
  secretRef: s?.secretRef ?? '',
  encrypt: s?.encrypt ?? true,
  trustServerCertificate: s?.trustServerCertificate ?? false,
})
const error = ref('')
const fieldErrors = ref<Record<string, string>>({})

async function submit() {
  error.value = ''
  fieldErrors.value = {}
  const input: SourceInput = { ...form, port: form.port ? Number(form.port) : null }
  try {
    emit('saved', s ? await sourcesApi.update(s.id, input) : await sourcesApi.create(input))
  } catch (e) {
    if (e instanceof ApiError) fieldErrors.value = Object.fromEntries(e.errors.map((x) => [x.path, x.message]))
    error.value = describe(e)
  }
}
</script>

<template>
  <form class="grid" @submit.prevent="submit">
    <label for="displayName">Nom</label>
    <span><input id="displayName" v-model="form.displayName" required /> <small class="error">{{ fieldErrors.displayName }}</small></span>
    <label for="engine">Moteur</label>
    <select id="engine" v-model="form.engine" :disabled="!!s">
      <option value="mysql">MySQL</option>
      <option value="sqlserver">SQL Server</option>
    </select>
    <label for="host">Hote</label>
    <span><input id="host" v-model="form.host" /> <small class="error">{{ fieldErrors.host }}</small></span>
    <label for="port">Port</label>
    <input id="port" v-model="form.port" type="number" />
    <label for="database">Base</label>
    <span><input id="database" v-model="form.database" /> <small class="error">{{ fieldErrors.database }}</small></span>
    <label for="username">Utilisateur</label>
    <input id="username" v-model="form.username" />
    <label for="secretRef">Reference du secret</label>
    <span>
      <input id="secretRef" v-model="form.secretRef" />
      <small> (variable DATADICO_SECRET_&lt;REF&gt; ou secrets.json, jamais le mot de passe)</small>
      <small class="error">{{ fieldErrors.secretRef }}</small>
    </span>
    <label for="encrypt">Chiffrement</label>
    <span>
      <input id="encrypt" v-model="form.encrypt" type="checkbox" />
      <label><input v-model="form.trustServerCertificate" type="checkbox" /> faire confiance au certificat</label>
    </span>
    <template v-if="!s">
      <label for="description">Description</label>
      <textarea id="description" v-model="form.description"></textarea>
    </template>
    <span></span>
    <span>
      <button type="submit">Enregistrer</button>
      <button type="button" @click="emit('cancel')">Annuler</button>
      <span class="error">{{ error }}</span>
    </span>
  </form>
</template>
