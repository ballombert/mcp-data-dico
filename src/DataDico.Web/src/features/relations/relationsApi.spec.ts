import { describe, expect, it, vi } from 'vitest'
import { mockFetch } from '../../test/fetchMock'
import { relationsApi } from './relationsApi'

describe('relationsApi', () => {
  it('uses ETag when updating a relation', async () => {
    const fetch = mockFetch(() => ({ body: { id: 'r' } }))
    await relationsApi.put('r', {
      fromObjectId: 1, toObjectId: 2, description: 'jointure',
      columnPairs: [{ fromColumnId: 10, toColumnId: 20 }],
    }, '"3"')
    const init = vi.mocked(fetch).mock.calls[0]![1] as RequestInit
    expect(init.method).toBe('PUT')
    expect(new Headers(init.headers).get('If-Match')).toBe('"3"')
  })

  it('supports deletes without expecting a JSON body', async () => {
    const fetch = mockFetch(() => ({ status: 204 }))
    await relationsApi.delete('r', '"2"')
    const init = vi.mocked(fetch).mock.calls[0]![1] as RequestInit
    expect(init.method).toBe('DELETE')
  })
})
