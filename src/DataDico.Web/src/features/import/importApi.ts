import { api, json } from '../../api/client'
import type { ApplyResult, Preview } from '../../api/types'

export interface Resolution {
  resolution?: 'create' | 'associate'
  targetSourceId?: string
}

export const importApi = {
  previewFile(file: File, r: Resolution = {}) {
    const form = new FormData()
    form.append('file', file)
    if (r.resolution) form.append('resolution', r.resolution)
    if (r.targetSourceId) form.append('targetSourceId', r.targetSourceId)
    return api<Preview>('/api/imports/preview', { method: 'POST', body: form })
  },
  previewOperation: (operationId: string, r: Resolution = {}) =>
    api<Preview>('/api/imports/preview', json('POST', { snapshotOperationId: operationId, ...r })),
  apply: (previewId: string) => api<ApplyResult>(`/api/imports/${previewId}/apply`, json('POST')),
  discard: (previewId: string) => api<void>(`/api/imports/${previewId}`, { method: 'DELETE' }),
}
