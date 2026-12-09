import { afterEach, describe, expect, it, vi } from 'vitest'
import { annotationsApi } from './annotationsApi'

afterEach(() => vi.unstubAllGlobals())

describe('annotationsApi', () => {
  it('reads ETag and sends it back as If-Match', async () => {
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(new Response(JSON.stringify({
        target: { type: 'object', id: 7, qualifiedName: 'sales.orders' },
        annotation: { descriptionStatus: 'undocumented', domain: null, isIgnored: false },
        annotationVersion: 3,
      }), { status: 200, headers: { 'Content-Type': 'application/json', ETag: '"3"' } }))
      .mockResolvedValueOnce(new Response(JSON.stringify({
        target: { type: 'object', id: 7, qualifiedName: 'sales.orders' },
        annotation: { descriptionStatus: 'documented', description: 'Commandes', domain: 'Ventes', isIgnored: false },
        annotationVersion: 4,
      }), { status: 200, headers: { 'Content-Type': 'application/json', ETag: '"4"' } }))
    vi.stubGlobal('fetch', fetchMock)

    const current = await annotationsApi.get('object', 7)
    expect(current.etag).toBe('"3"')
    const updated = await annotationsApi.put('object', 7, {
      descriptionStatus: 'documented', description: 'Commandes', domain: 'Ventes', isIgnored: false,
    }, current.etag!)
    expect(updated.etag).toBe('"4"')
    const init = fetchMock.mock.calls[1][1] as RequestInit
    expect(new Headers(init.headers).get('If-Match')).toBe('"3"')
    expect(new Headers(init.headers).get('X-DataDico-Request')).toBe('1')
  })

  it('exposes the current annotation on a 409 conflict', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(JSON.stringify({
      code: 'annotation-conflict', detail: 'Conflit',
      current: { descriptionStatus: 'documented', description: 'Courante', domain: null, isIgnored: false },
      currentVersion: 5,
    }), { status: 409, headers: { 'Content-Type': 'application/json' } })))

    await expect(annotationsApi.put('object', 7, {
      descriptionStatus: 'documented', description: 'Locale', domain: null, isIgnored: false,
    }, '"3"')).rejects.toMatchObject({ status: 409, currentVersion: 5 })
  })
})
