<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { describe } from '../../api/client'
import type { ConnectionTest, Source } from '../../api/types'
import ConnectionTestResult from './ConnectionTestResult.vue'
import ScopePicker from './ScopePicker.vue'
import SourceForm from './SourceForm.vue'
import AnnotationEditor from '../catalog/AnnotationEditor.vue'
import ExportDictionaryButton from '../export/ExportDictionaryButton.vue'
import { sourcesApi } from './sourcesApi'

const sources = ref<Source[]>([])
const error = ref('')
const editing = ref<Source | 'new' | null>(null)
const tests = ref<Record<string, ConnectionTest>>({})
const testing = ref<string | null>(null)
const scopeFor = ref<string | null>(null)
const annotationFor = ref<string | null>(null)

async function load() {
  try {
    sources.value = await sourcesApi.list()
  } catch (e) {
    error.value = describe(e)
  }
}

async function test(s: Source) {
  testing.value = s.id
  try {
    tests.value[s.id] = await sourcesApi.test(s.id)
  } catch (e) {
    error.value = describe(e)
  } finally {
    testing.value = null
  }
}

async function saved() {
  editing.value = null
  await load()
}

onMounted(load)
</script>

<template>
  <h1>Sources</h1>
  <p class="error">{{ error }}</p>
  <button v-if="!editing" @click="editing = 'new'">Nouvelle source</button>
  <SourceForm v-if="editing" :key="editing === 'new' ? 'new' : editing.id" :source="editing === 'new' ? undefined : editing" @saved="saved" @cancel="editing = null" />
  <table>
    <thead>
      <tr><th>Nom</th><th>Moteur</th><th>Connexion</th><th>Objets</th><th>Dernier import</th><th></th></tr>
    </thead>
    <tbody>
      <template v-for="s in sources" :key="s.id">
        <tr>
          <td>{{ s.displayName }}<br /><small>{{ s.key }}</small></td>
          <td>{{ s.engine }}</td>
          <td>
            <span class="badge" :class="{ warn: s.connectionStatus !== 'configured' }">{{ s.connectionStatus === 'configured' ? 'configuree' : 'non configuree' }}</span>
            <span v-if="s.connectionStatus === 'configured' && !s.secretAvailable" class="badge warn">secret absent</span>
          </td>
          <td>{{ s.objectCount }}</td>
          <td>{{ s.lastImportedAt ? new Date(s.lastImportedAt).toLocaleString() : '-' }}</td>
          <td>
            <button @click="editing = s">Modifier</button>
            <button @click="annotationFor = annotationFor === s.id ? null : s.id">Description</button>
            <ExportDictionaryButton :source-id="s.id" />
            <template v-if="s.connectionStatus === 'configured'">
              <button :disabled="testing === s.id" @click="test(s)">Tester</button>
              <button @click="scopeFor = scopeFor === s.id ? null : s.id">Extraire...</button>
            </template>
          </td>
        </tr>
        <tr v-if="tests[s.id] || scopeFor === s.id || annotationFor === s.id">
          <td colspan="6">
            <ConnectionTestResult v-if="tests[s.id]" :result="tests[s.id]" />
            <ScopePicker v-if="scopeFor === s.id" :source="s" />
            <AnnotationEditor v-if="annotationFor === s.id" type="source" :id="s.id" @saved="load" />
          </td>
        </tr>
      </template>
    </tbody>
  </table>
</template>
