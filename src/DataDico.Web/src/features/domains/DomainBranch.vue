<script setup lang="ts">
import type { Domain } from './domainsApi'

defineProps<{ domain: Domain; depth: number }>()
defineEmits<{ edit: [domain: Domain]; remove: [domain: Domain] }>()
</script>

<template>
  <div :style="{ marginLeft: `${depth * 24}px` }" class="domain-row">
    <v-icon :icon="domain.icon" :color="domain.color" />
    <strong :style="{ color: domain.color }">{{ domain.name }}</strong>
    <span>{{ domain.directObjectCount }} objet(s)</span>
    <v-btn icon="mdi-pencil-outline" size="x-small" variant="text" :aria-label="`Modifier ${domain.name}`" @click="$emit('edit', domain)" />
    <v-btn icon="mdi-delete-outline" size="x-small" variant="text" :aria-label="`Supprimer ${domain.name}`" @click="$emit('remove', domain)" />
  </div>
  <DomainBranch
    v-for="child in domain.children"
    :key="child.id"
    :domain="child"
    :depth="depth + 1"
    @edit="$emit('edit', $event)"
    @remove="$emit('remove', $event)"
  />
</template>
