<script setup lang="ts">
import { ref, watch } from 'vue'
import { describe } from '../../api/client'
import type { CatalogObject } from '../../api/types'
import { catalogApi } from './catalogApi'

const props = defineProps<{ id: string }>()
const obj = ref<CatalogObject | null>(null)
const error = ref('')

watch(
  () => props.id,
  async (id) => {
    error.value = ''
    obj.value = null
    try {
      obj.value = await catalogApi.object(id)
    } catch (e) {
      error.value = describe(e)
    }
  },
  { immediate: true },
)

const cols = (c: string[]) => c.join(', ')
</script>

<template>
  <p><RouterLink to="/catalog">&larr; Catalogue</RouterLink></p>
  <p class="error">{{ error }}</p>
  <template v-if="obj">
    <h1>{{ obj.qualifiedName }} <span class="badge">{{ obj.kind }}</span>
      <span v-if="obj.status === 'retired'" class="badge warn">retire</span></h1>
    <p>Source : {{ obj.sourceName }}</p>
    <p v-if="obj.comment"><em>Commentaire natif :</em> {{ obj.comment }}</p>

    <h2>Colonnes</h2>
    <table class="columns">
      <thead><tr><th>#</th><th>Nom</th><th>Type</th><th>Null</th><th>Defaut</th><th>Commentaire natif</th></tr></thead>
      <tbody>
        <tr v-for="c in obj.columns" :key="c.name">
          <td>{{ c.ordinal }}</td>
          <td>{{ c.name }}
            <span v-if="c.isIdentity" class="badge">identite</span>
            <span v-if="c.isComputed" class="badge">calculee</span></td>
          <td>{{ c.nativeType }}</td>
          <td>{{ c.isNullable ? 'oui' : 'non' }}</td>
          <td>{{ c.defaultValue ?? '' }}</td>
          <td>{{ c.comment ?? '' }}</td>
        </tr>
      </tbody>
    </table>
    <template v-if="obj.retiredColumns.length">
      <h3>Colonnes retirees</h3>
      <ul><li v-for="c in obj.retiredColumns" :key="c.name">{{ c.name }} ({{ c.nativeType }})</li></ul>
    </template>

    <h2>Cles</h2>
    <p v-if="obj.primaryKey">Cle primaire {{ obj.primaryKey.name ?? '' }} : ({{ cols(obj.primaryKey.columns) }})</p>
    <p v-else>Pas de cle primaire.</p>
    <ul v-if="obj.uniqueConstraints.length">
      <li v-for="u in obj.uniqueConstraints" :key="u.name ?? cols(u.columns)">Unique {{ u.name ?? '' }} : ({{ cols(u.columns) }})</li>
    </ul>

    <h2>Cles etrangeres</h2>
    <ul class="fks">
      <li v-for="fk in obj.foreignKeys" :key="fk.name">
        {{ fk.name }} : ({{ cols(fk.columns) }}) &rarr;
        <RouterLink v-if="fk.referencedObjectId" :to="`/catalog/objects/${fk.referencedObjectId}`">{{ fk.referencedSchema }}.{{ fk.referencedObject }}</RouterLink>
        <span v-else>{{ fk.referencedSchema }}.{{ fk.referencedObject }} (hors catalogue)</span>
        ({{ cols(fk.referencedColumns) }})
      </li>
      <li v-if="!obj.foreignKeys.length">Aucune.</li>
    </ul>
    <h3>Referencee par</h3>
    <ul>
      <li v-for="r in obj.referencedBy" :key="`${r.objectId}-${r.foreignKey}`">
        <RouterLink :to="`/catalog/objects/${r.objectId}`">{{ r.qualifiedName }}</RouterLink>
        {{ r.foreignKey }} ({{ cols(r.columns) }}) &rarr; ({{ cols(r.referencedColumns) }})
      </li>
      <li v-if="!obj.referencedBy.length">Aucun objet.</li>
    </ul>

    <h2>Index</h2>
    <table v-if="obj.indexes.length">
      <thead><tr><th>Nom</th><th>Unique</th><th>Colonnes</th><th>Filtre</th></tr></thead>
      <tbody>
        <tr v-for="ix in obj.indexes" :key="ix.name">
          <td>{{ ix.name }} <span v-if="ix.isPrimaryKey" class="badge">PK</span></td>
          <td>{{ ix.isUnique ? 'oui' : 'non' }}</td>
          <td>{{ ix.columns.map((c) => `${c.name ?? c.expression}${c.isDescending ? ' DESC' : ''}${c.isIncluded ? ' (incluse)' : ''}`).join(', ') }}</td>
          <td>{{ ix.filter ?? '' }}</td>
        </tr>
      </tbody>
    </table>
    <p v-else>Aucun index.</p>
  </template>
</template>
