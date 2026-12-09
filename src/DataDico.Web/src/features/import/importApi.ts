import { api, json } from '../../api/client'
import type { ApplyResult, ChangesPage, ConflictPage, DriftRowsPage, Preview } from '../../api/types'

export interface Resolution {
  resolution?: 'create' | 'associate'
  targetSourceId?: string
}

function query(params: Record<string, string | number | boolean | undefined>) {
  const search = new URLSearchParams()
  Object.entries(params).forEach(([key, value]) => {
    if (key === 'direction' && !params.sort) return
    if (value !== undefined && value !== '') search.set(key, String(value))
  })
  return search.toString()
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
  conflicts: (previewId: string, page = 1, pageSize = 50, filters: {
    target?: string; choice?: string; sort?: string; direction?: string
  } = {}) =>
    api<ConflictPage>(`/api/imports/${previewId}/conflicts?${query({ ...filters, page, pageSize })}`),
  changes: (previewId: string, page = 1, pageSize = 25, filters: {
    change?: string; search?: string; kind?: string; sort?: string; direction?: string
  } = {}) =>
    api<ChangesPage>(`/api/imports/${previewId}/changes?${query({ ...filters, page, pageSize })}`),
  driftRows: (previewId: string, page = 1, pageSize = 25, filters: {
    object?: string; column?: string; change?: string; annotatedOnly?: boolean; sort?: string; direction?: string
  } = {}) =>
    api<DriftRowsPage>(`/api/imports/${previewId}/changes/rows?${query({ ...filters, page, pageSize })}`),
  resolve: (previewId: string, previewVersion: number, all?: 'keep-local' | 'replace', items: { id: string; choice: 'keep-local' | 'replace' }[] = []) =>
    api<Preview>(`/api/imports/${previewId}/resolutions`, json('PUT', { previewVersion, all, items })),
  renames: (previewId: string, items: { fromObjectId: number; to: { schema: string; name: string } }[]) =>
    api<Preview>(`/api/imports/${previewId}/renames`, json('PUT', { items })),
  apply: (previewId: string, previewVersion: number) =>
    api<ApplyResult>(`/api/imports/${previewId}/apply`, json('POST', { previewVersion })),
  discard: (previewId: string) => api<void>(`/api/imports/${previewId}`, { method: 'DELETE' }),
}
