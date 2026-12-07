export class ApiError extends Error {
  constructor(
    public status: number,
    public code: string,
    message: string,
    public correlationId?: string,
    public errors: { path: string; code: string; message: string }[] = [],
  ) {
    super(message)
  }
}

export async function api<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers)
  headers.set('X-DataDico-Request', '1')
  if (init.body && typeof init.body === 'string') headers.set('Content-Type', 'application/json')
  const res = await fetch(path, { ...init, headers })
  if (!res.ok) {
    let body: Record<string, unknown> = {}
    try {
      body = await res.json()
    } catch {
      /* corps non JSON */
    }
    throw new ApiError(
      res.status,
      (body.code as string) ?? `http-${res.status}`,
      (body.detail as string) ?? (body.title as string) ?? res.statusText,
      body.correlationId as string | undefined,
      (body.errors as ApiError['errors']) ?? [],
    )
  }
  if (res.status === 204) return undefined as T
  return (await res.json()) as T
}

export const json = (method: string, body?: unknown): RequestInit => ({
  method,
  body: body === undefined ? undefined : JSON.stringify(body),
})

export function describe(e: unknown): string {
  if (e instanceof ApiError) return `${e.message} [${e.code}]${e.correlationId ? ` (correlation ${e.correlationId})` : ''}`
  return e instanceof Error ? e.message : String(e)
}
