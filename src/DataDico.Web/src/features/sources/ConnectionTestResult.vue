<script setup lang="ts">
import type { ConnectionTest } from '../../api/types'
defineProps<{ result: ConnectionTest }>()
</script>

<template>
  <div :class="result.ok ? 'ok' : 'error'" data-test="connection-result">
    <strong>{{ result.ok ? 'Connexion reussie' : 'Echec' }}</strong>
    <span v-if="result.category"> [{{ result.category }}]</span> : {{ result.message }}
    <span v-if="result.providerErrorCode"> (code {{ result.providerErrorCode }})</span>
    <span v-if="result.serverVersion"> - version {{ result.serverVersion }}</span>
    <span v-if="result.ok"> - {{ result.introspection.visibleSchemaCount }} schema(s) visible(s)</span>
  </div>
</template>
