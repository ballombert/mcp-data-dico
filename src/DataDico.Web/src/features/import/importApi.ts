import { api, json } from '../../api/client'
import type { ApplyResult, ChangesPage, ConflictPage, Preview } from '../../api/types'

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
  conflicts: (previewId: string, page = 1, pageSize = 50) =>
    api<ConflictPage>(`/api/imports/${previewId}/conflicts?page=${page}&pageSize=${pageSize}`),
  changes: (previewId: string, annotatedOnly = false, page = 1, pageSize = 25) =>
    api<ChangesPage>(`/api/imports/${previewId}/changes?change=modified&annotatedOnly=${annotatedOnly}&page=${page}&pageSize=${pageSize}`),
  resolve: (previewId: string, all?: 'keep-local' | 'replace', items: { id: string; choice: 'keep-local' | 'replace' }[] = []) =>
    api<Preview>(`/api/imports/${previewId}/resolutions`, json('PUT', { all, items })),
  renames: (previewId: string, items: { fromObjectId: number; to: { schema: string; name: string } }[]) =>
    api<Preview>(`/api/imports/${previewId}/renames`, json('PUT', { items })),
  apply: (previewId: string, previewVersion: number) =>
    api<ApplyResult>(`/api/imports/${previewId}/apply`, json('POST', { previewVersion })),
  discard: (previewId: string) => api<void>(`/api/imports/${previewId}`, { method: 'DELETE' }),
}
