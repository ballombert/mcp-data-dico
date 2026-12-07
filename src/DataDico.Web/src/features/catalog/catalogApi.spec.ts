import { describe, expect, it } from 'vitest'
import { searchUrl } from './catalogApi'

describe('searchUrl', () => {
  it('omits empty parameters', () => {
    expect(searchUrl({ q: '', sourceId: undefined, page: 1 })).toBe('/api/catalog/search?page=1')
  })
  it('encodes the query text', () => {
    expect(searchUrl({ q: 'a&b %', filter: 'undocumented' })).toBe('/api/catalog/search?q=a%26b+%25&filter=undocumented')
  })
})
