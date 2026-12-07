import { api, json } from '../../api/client'
import type { Operation } from '../../api/types'

export const operationsApi = {
  list: () => api<Operation[]>('/api/operations'),
  get: (id: string) => api<Operation>(`/api/operations/${id}`),
  cancel: (id: string) => api<Operation>(`/api/operations/${id}/cancel`, json('POST')),
  snapshotUrl: (id: string) => `/api/operations/${id}/snapshot`,
}

export const isActive = (op: Operation) => op.state === 'pending' || op.state === 'running'
