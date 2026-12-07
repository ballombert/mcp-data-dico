import { flushPromises, mount, RouterLinkStub } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import { mockFetch } from '../../test/fetchMock'
import CatalogView from './CatalogView.vue'

afterEach(() => vi.unstubAllGlobals())

async function mountAt(path = '/catalog') {
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/catalog', component: CatalogView }] })
  await router.push(path)
  await router.isReady()
  return mount(CatalogView, { global: { plugins: [router], stubs: { RouterLink: RouterLinkStub } } })
}

const item = (id: number, schema: string, name: string, sourceName: string) => ({
  id, sourceId: `s${id}`, sourceName, schema, name, qualifiedName: `${schema}.${name}`, kind: 'table', status: 'active', summary: null, columnCount: 3,
})

describe('CatalogView', () => {
  it('shows homonyms with qualified names and their source', async () => {
    mockFetch((url) => {
      if (url === '/api/sources') return { body: [] }
      if (url.startsWith('/api/catalog/search')) return { body: { items: [item(1, 'sales', 'orders', 'A'), item(2, 'archive', 'orders', 'B')], total: 2, page: 1, pageSize: 25 } }
    })
    const w = await mountAt()
    await flushPromises()
    const text = w.text()
    expect(text).toContain('sales.orders')
    expect(text).toContain('archive.orders')
    expect(text).toContain('2 objet(s)')
  })

  it('sends the undocumented filter and paginates without losing the total', async () => {
    const f = mockFetch((url) => {
      if (url === '/api/sources') return { body: [] }
      if (url.startsWith('/api/catalog/search')) return { body: { items: [item(1, 'dbo', 't', 'A')], total: 60, page: 1, pageSize: 25 } }
    })
    const w = await mountAt()
    await flushPromises()
    await w.find('select[aria-label="Filtre"]').setValue('undocumented')
    await w.find('form').trigger('submit')
    await flushPromises()
    expect(String(f.mock.calls.at(-1)![0])).toContain('filter=undocumented')
    expect(w.text()).toContain('page 1 / 3')
    await w.findAll('nav button')[1].trigger('click')
    await flushPromises()
    expect(String(f.mock.calls.at(-1)![0])).toContain('page=2')
  })

  it('displays API errors instead of an empty result', async () => {
    mockFetch((url) => {
      if (url === '/api/sources') return { body: [] }
      return { status: 400, body: { code: 'validation-failed', detail: 'Parametres de recherche invalides.' } }
    })
    const w = await mountAt()
    await flushPromises()
    expect(w.find('.error').text()).toContain('validation-failed')
    expect(w.text()).not.toContain('Aucun objet')
  })

  it('filters on the source given in the query string (link after import)', async () => {
    const f = mockFetch((url) => {
      if (url === '/api/sources') return { body: [] }
      if (url.startsWith('/api/catalog/search')) return { body: { items: [], total: 0, page: 1, pageSize: 25 } }
    })
    await mountAt('/catalog?sourceId=abc')
    await flushPromises()
    expect(String(f.mock.calls.at(-1)![0])).toContain('sourceId=abc')
  })
})
