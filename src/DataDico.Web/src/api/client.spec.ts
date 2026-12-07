import { afterEach, describe as suite, expect, it, vi } from 'vitest'
import { mockFetch } from '../test/fetchMock'
import { api, ApiError, describe, json } from './client'

afterEach(() => vi.unstubAllGlobals())

suite('api client', () => {
  it('sends the anti-CSRF header and JSON content type on mutations', async () => {
    const f = mockFetch(() => ({ body: { ok: true } }))
    await api('/api/sources', json('POST', { a: 1 }))
    const headers = f.mock.calls[0][1]!.headers as Headers
    expect(headers.get('X-DataDico-Request')).toBe('1')
    expect(headers.get('Content-Type')).toBe('application/json')
  })

  it('maps problem details to ApiError with code, correlation and field errors', async () => {
    mockFetch(() => ({
      status: 400,
      body: { code: 'validation-failed', detail: 'Invalide', correlationId: 'c-1', errors: [{ path: 'host', code: 'required', message: 'x' }] },
    }))
    const err = (await api('/api/x').catch((e: unknown) => e)) as ApiError
    expect(err).toBeInstanceOf(ApiError)
    expect(err.status).toBe(400)
    expect(err.errors[0].path).toBe('host')
    expect(describe(err)).toBe('Invalide [validation-failed] (correlation c-1)')
  })

  it('returns undefined on 204', async () => {
    mockFetch(() => ({ status: 204 }))
    expect(await api('/api/imports/x', { method: 'DELETE' })).toBeUndefined()
  })
})
