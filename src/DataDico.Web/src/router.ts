import { createRouter, createWebHistory } from 'vue-router'
import SourcesView from './features/sources/SourcesView.vue'
import OperationsView from './features/operations/OperationsView.vue'
import OperationDetail from './features/operations/OperationDetail.vue'
import ImportView from './features/import/ImportView.vue'
import CatalogView from './features/catalog/CatalogView.vue'
import ObjectView from './features/catalog/ObjectView.vue'
import DomainsView from './features/domains/DomainsView.vue'

export const routes = [
  { path: '/', redirect: '/sources' },
  { path: '/sources', component: SourcesView },
  { path: '/operations', component: OperationsView },
  { path: '/operations/:id', component: OperationDetail, props: true },
  { path: '/import', component: ImportView },
  { path: '/catalog', component: CatalogView },
  { path: '/catalog/objects/:id', component: ObjectView, props: true },
  { path: '/domains', component: DomainsView },
]

export const router = createRouter({ history: createWebHistory(), routes })
