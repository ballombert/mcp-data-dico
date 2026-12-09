import { api, apiWithMeta, json } from '../../api/client'

export interface Domain {
  id: string
  key: string
  name: string
  description: string | null
  icon: string
  color: string
  parentId: string | null
  version: number
  directObjectCount: number
  children: Domain[]
}

export interface DomainInput {
  name: string
  description?: string | null
  icon: string
  color?: string | null
  parentId?: string | null
}

export interface BulkObjectVersion {
  id: number
  annotationVersion: number
}

export const domainsApi = {
  list: () => api<Domain[]>('/api/domains/'),
  objectDomains: (objectId: number) => api<string[]>(`/api/domains/objects/${objectId}`),
  create: (input: DomainInput) => api<Domain>('/api/domains/', json('POST', input)),
  update: (id: string, version: number, input: DomainInput) =>
    apiWithMeta<Domain>(`/api/domains/${encodeURIComponent(id)}`, {
      ...json('PUT', input),
      headers: { 'If-Match': `"${version}"` },
    }),
  remove: (id: string) => api<void>(`/api/domains/${encodeURIComponent(id)}`, { method: 'DELETE' }),
  assignObject: (domainIds: string[], objectId: number, version: number) =>
    apiWithMeta<void>(`/api/domains/objects/${objectId}`, {
      ...json('PUT', { domainIds }),
      headers: { 'If-Match': String(version) },
    }),
  bulk: (action: 'add' | 'remove', domainId: string, objects: BulkObjectVersion[]) =>
    api<{ changed: number }>(`/api/domains/bulk/${action}`, json('POST', { domainId, objects })),
  merge: (sourceId: string, targetId: string) =>
    api<void>('/api/domains/merge', json('POST', { sourceId, targetId })),
  importDefinitions: (document: unknown) =>
    api<{ added: number }>('/api/domains/import', json('POST', document)),
}
