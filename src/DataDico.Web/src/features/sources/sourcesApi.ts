import { api, json } from '../../api/client'
import type { ConnectionTest, SchemaInfo, Source, SourceInput } from '../../api/types'

export const sourcesApi = {
  list: () => api<Source[]>('/api/sources'),
  create: (input: SourceInput) => api<Source>('/api/sources', json('POST', input)),
  update: (id: string, input: SourceInput) => api<Source>(`/api/sources/${id}`, json('PUT', input)),
  test: (id: string) => api<ConnectionTest>(`/api/sources/${id}/test`, json('POST')),
  schemas: (id: string) => api<{ schemas: SchemaInfo[] }>(`/api/sources/${id}/schemas`),
  extract: (id: string, schemas: string[]) => api<{ operationId: string }>(`/api/sources/${id}/extractions`, json('POST', { schemas })),
}
