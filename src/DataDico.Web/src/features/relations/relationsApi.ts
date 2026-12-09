import { ApiError, api, apiWithMeta, json } from '../../api/client'
import type { BusinessRelation, RelationInput } from '../../api/types'

export const relationsApi = {
  list: (p: { sourceId?: string; objectId?: number; status?: string; page?: number; pageSize?: number }) => {
    const qs = new URLSearchParams()
    Object.entries(p).forEach(([key, value]) => {
      if (value !== undefined && value !== '') qs.set(key, String(value))
    })
    return api<{ items: BusinessRelation[]; total: number; page: number; pageSize: number }>(
      `/api/relations${qs.size ? `?${qs}` : ''}`,
    )
  },
  get: (id: string) => apiWithMeta<BusinessRelation>(`/api/relations/${encodeURIComponent(id)}`),
  create: (body: RelationInput) =>
    apiWithMeta<BusinessRelation>('/api/relations', json('POST', body)),
  put: (id: string, body: RelationInput, etag: string) =>
    apiWithMeta<BusinessRelation>(`/api/relations/${encodeURIComponent(id)}`,
      { ...json('PUT', body), headers: { 'If-Match': etag } }),
  async delete(id: string, etag: string) {
    const res = await fetch(`/api/relations/${encodeURIComponent(id)}`, {
      method: 'DELETE', headers: { 'X-DataDico-Request': '1', 'If-Match': etag },
    })
    if (!res.ok) {
      let body: Record<string, unknown> = {}
      try { body = await res.json() } catch { /* no JSON */ }
      throw new ApiError(res.status, (body.code as string) ?? 'http-error', (body.detail as string) ?? res.statusText,
        body.correlationId as string | undefined, body.errors as never, body.current,
        typeof body.currentVersion === 'number' ? body.currentVersion : undefined)
    }
  },
}
