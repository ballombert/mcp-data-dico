import { vi } from 'vitest'

export type Route = (url: string, init?: RequestInit) => { status?: number; body?: unknown } | undefined

/** Remplace fetch par une table de routes ; renvoie le mock pour inspecter les appels. */
export function mockFetch(route: Route) {
  const fn = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const url = String(input)
    const r = route(url, init) ?? { status: 404, body: { code: 'not-mocked', title: url } }
    const status = r.status ?? 200
    return new Response(status === 204 ? null : JSON.stringify(r.body ?? {}), {
      status,
      headers: { 'Content-Type': 'application/json' },
    })
  })
  vi.stubGlobal('fetch', fn)
  return fn
}
