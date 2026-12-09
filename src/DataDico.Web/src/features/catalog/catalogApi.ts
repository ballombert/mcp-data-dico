import { api } from '../../api/client'
import type { CatalogObject, SearchResponse } from '../../api/types'

export interface SearchParams {
  q?: string
  sourceId?: string
  schema?: string
  schemaContains?: string
  kind?: string
  filter?: 'all' | 'undocumented' | 'cleared' | 'retired' | 'ignored'
  domain?: string
  includeDomainDescendants?: boolean
  sort?: 'object' | 'source' | 'kind' | 'columns'
  direction?: 'asc' | 'desc'
  page?: number
  pageSize?: number
}

export function searchUrl(p: SearchParams): string {
  const qs = new URLSearchParams()
  for (const [k, v] of Object.entries(p)) if (v !== undefined && v !== '' && v !== null) qs.set(k, String(v))
  const s = qs.toString()
  return `/api/catalog/search${s ? `?${s}` : ''}`
}

export const catalogApi = {
  search: (p: SearchParams) => api<SearchResponse>(searchUrl(p)),
  schemas: (sourceId?: string) =>
    api<{ sourceId: string; schema: string; objectCount: number }[]>(
      `/api/catalog/schemas${sourceId ? `?sourceId=${encodeURIComponent(sourceId)}` : ''}`,
    ),
  object: (id: number | string) => api<CatalogObject>(`/api/catalog/objects/${encodeURIComponent(String(id))}`),
}
