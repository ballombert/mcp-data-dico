<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { describe } from '../../api/client'
import { domainsApi, type Domain, type DomainInput } from './domainsApi'
import ImportFileButton from '../ImportFileButton.vue'

const roots = ref<Domain[]>([])
const loading = ref(false)
const error = ref('')
const notice = ref('')
const importing = ref(false)
const formOpen = ref(false)
const mergeOpen = ref(false)
const saving = ref(false)
const merging = ref(false)
const formError = ref('')
const mergeError = ref('')
const form = reactive<DomainInput>({
  name: '',
  description: '',
  icon: 'mdi-folder-outline',
  color: '#226B66',
  parentId: null,
})
const editing = ref<Domain | null>(null)
const mergeSource = ref('')
const mergeTarget = ref('')

const allDomains = computed(() => {
  const rows: { domain: Domain; path: string; parent: string }[] = []
  const visit = (domain: Domain, parent: string) => {
    const path = parent ? `${parent} / ${domain.name}` : domain.name
    rows.push({ domain, path, parent })
    domain.children.forEach(child => visit(child, path))
  }
  roots.value.forEach(root => visit(root, ''))
  return rows
})
const colors = ['#226B66', '#2F80ED', '#8E44AD', '#C0392B', '#D35400', '#7D6608', '#1E8449', '#566573']

function resetForm() {
  editing.value = null
  form.name = ''
  form.description = ''
  form.icon = 'mdi-folder-outline'
  form.color = '#226B66'
  form.parentId = null
}

function showCreate() {
  resetForm()
  formError.value = ''
  formOpen.value = true
}

function setFormOpen(open: boolean) {
  formOpen.value = open
  if (!open) {
    resetForm()
    formError.value = ''
  }
}

function setMergeOpen(open: boolean) {
  mergeOpen.value = open
  if (!open) {
    mergeSource.value = ''
    mergeTarget.value = ''
    mergeError.value = ''
  }
}

async function load() {
  loading.value = true
  error.value = ''
  try {
    roots.value = await domainsApi.list()
  } catch (e) {
    error.value = describe(e)
  } finally {
    loading.value = false
  }
}

async function save() {
  if (saving.value) return
  formError.value = ''
  saving.value = true
  try {
    if (editing.value) {
      await domainsApi.update(editing.value.id, editing.value.version, {
        name: form.name,
        description: form.description,
        icon: form.icon,
        color: form.parentId ? undefined : form.color,
        parentId: form.parentId || null,
      })
    } else {
      await domainsApi.create({ ...form, parentId: form.parentId || null })
    }
    setFormOpen(false)
    await load()
  } catch (e) {
    formError.value = describe(e)
  } finally {
    saving.value = false
  }
}

function edit(domain: Domain) {
  formError.value = ''
  editing.value = domain
  form.name = domain.name
  form.description = domain.description ?? ''
  form.icon = domain.icon
  form.color = domain.color
  form.parentId = domain.parentId
  formOpen.value = true
}

async function importFile(file: File) {
  error.value = ''
  notice.value = ''
  importing.value = true
  try {
    if (file.size > 5_000_000) throw new Error('Le fichier dépasse la limite de 5 Mo.')
    const document: unknown = JSON.parse(await file.text())
    const result = await domainsApi.importDefinitions(document)
    await load()
    notice.value = `${result.added} domaine(s) importé(s).`
  } catch (e) {
    error.value = describe(e)
  } finally {
    importing.value = false
  }
}

async function remove(domain: Domain) {
  if (!window.confirm(`Supprimer le domaine "${domain.name}" ?`)) return
  try {
    await domainsApi.remove(domain.id)
    await load()
  } catch (e) {
    error.value = describe(e)
  }
}

async function merge() {
  if (merging.value || !mergeSource.value || !mergeTarget.value || mergeSource.value === mergeTarget.value) return
  if (!window.confirm('Fusionner ces deux domaines ?')) return
  mergeError.value = ''
  merging.value = true
  try {
    await domainsApi.merge(mergeSource.value, mergeTarget.value)
    setMergeOpen(false)
    await load()
  } catch (e) {
    mergeError.value = describe(e)
  } finally {
    merging.value = false
  }
}

onMounted(load)
</script>

<template>
  <h1>Domaines</h1>
  <p class="error" role="alert">{{ error }}</p>
  <p v-if="notice" role="status">{{ notice }}</p>
  <p v-if="loading">Chargement...</p>

  <div class="domain-actions">
    <v-btn color="primary" prepend-icon="mdi-plus" variant="flat" @click="showCreate">Créer un domaine</v-btn>
    <v-btn prepend-icon="mdi-source-merge" variant="tonal" @click="setMergeOpen(true)">Fusionner des domaines</v-btn>
  </div>
  <div class="domain-exchange">
    <v-btn href="/api/domains/export" download="domaines-datadico.json" prepend-icon="mdi-download" variant="tonal">
      Exporter les domaines JSON
    </v-btn>
    <ImportFileButton :disabled="importing" @selected="importFile" />
    <p>Les affectations ne sont pas incluses. Un conflit bloque tout l’import.</p>
  </div>
  <v-dialog :model-value="formOpen" :persistent="saving" :aria-label="editing ? 'Modifier le domaine' : 'Créer un domaine'" max-width="760" scrollable @update:model-value="setFormOpen">
    <v-card rounded="lg" class="domain-form">
      <v-card-title>{{ editing ? 'Modifier le domaine' : 'Créer un domaine' }}</v-card-title>
      <v-card-text class="domain-form__fields">
        <v-text-field v-model="form.name" label="Nom" maxlength="100" />
        <v-textarea v-model="form.description" label="Description" maxlength="4000" counter="4000" />
        <v-text-field v-model="form.icon" label="Icône MDI" maxlength="100" />
        <v-select
          v-model="form.parentId"
          :items="[{ title: 'Aucun (domaine racine)', value: null }, ...allDomains.filter(row => row.domain.id !== editing?.id).map(row => ({ title: row.path, value: row.domain.id }))]"
          label="Parent (facultatif)"
          hint="Sans parent, le domaine est une racine."
          persistent-hint
        />
        <v-select v-if="!form.parentId" v-model="form.color" :items="colors" label="Couleur" />
        <v-alert v-if="formError" type="error" variant="tonal" role="alert">{{ formError }}</v-alert>
      </v-card-text>
      <v-card-actions>
        <v-spacer />
        <v-btn :disabled="saving" variant="text" @click="setFormOpen(false)">Annuler</v-btn>
        <v-btn color="primary" :loading="saving" :disabled="saving" prepend-icon="mdi-content-save-outline" variant="flat" @click="save">
          {{ editing ? 'Enregistrer' : 'Créer' }}
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>

  <v-card variant="outlined" class="domain-tree">
    <v-card-title>Tableau des domaines</v-card-title>
    <v-card-text>
      <table v-if="allDomains.length">
        <thead><tr><th>Domaine</th><th>Parent</th><th>Description</th><th>Couleur</th><th>Objets directs</th><th>Actions</th></tr></thead>
        <tbody>
          <tr v-for="row in allDomains" :key="row.domain.id">
            <td><v-icon :icon="row.domain.icon" :color="row.domain.color" /> {{ row.path }}</td>
            <td>{{ row.parent || '—' }}</td>
            <td>{{ row.domain.description || '—' }}</td>
            <td>
              <span class="domain-color" :style="{ backgroundColor: row.domain.color }" aria-hidden="true" />
              {{ row.domain.color }}
            </td>
            <td>{{ row.domain.directObjectCount }}</td>
            <td>
              <v-btn icon="mdi-pencil-outline" size="x-small" variant="text" :aria-label="`Modifier ${row.path}`" @click="edit(row.domain)" />
              <v-btn icon="mdi-delete-outline" size="x-small" variant="text" :aria-label="`Supprimer ${row.path}`" @click="remove(row.domain)" />
            </td>
          </tr>
        </tbody>
      </table>
      <p v-else>Aucun domaine.</p>
    </v-card-text>
  </v-card>

  <v-dialog :model-value="mergeOpen" :persistent="merging" aria-label="Fusionner des domaines" max-width="760" scrollable @update:model-value="setMergeOpen">
    <v-card rounded="lg" class="domain-merge">
      <v-card-title>Fusionner des domaines</v-card-title>
      <v-card-text>
        <v-select v-model="mergeSource" :items="allDomains.map(row => ({ title: row.path, value: row.domain.id }))" label="Domaine source" />
        <v-select v-model="mergeTarget" :items="allDomains.map(row => ({ title: row.path, value: row.domain.id }))" label="Domaine cible" />
        <v-alert v-if="mergeError" type="error" variant="tonal" role="alert">{{ mergeError }}</v-alert>
      </v-card-text>
      <v-card-actions>
        <v-spacer />
        <v-btn :disabled="merging" variant="text" @click="setMergeOpen(false)">Annuler</v-btn>
        <v-btn color="primary" :loading="merging" :disabled="merging || !mergeSource || !mergeTarget || mergeSource === mergeTarget" variant="flat" @click="merge">
          Aperçu puis fusion
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>

<style scoped>
.domain-actions {
  display: flex;
  flex-wrap: wrap;
  gap: 0.75rem;
  margin-bottom: 1rem;
}

.domain-color {
  display: inline-block;
  width: 1em;
  height: 1em;
  margin-right: 0.35em;
  vertical-align: middle;
  border: 1px solid rgba(0, 0, 0, 0.3);
}
</style>
