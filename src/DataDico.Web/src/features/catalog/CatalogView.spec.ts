import { flushPromises, mount, RouterLinkStub } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import { createVuetify } from 'vuetify'
import { mockFetch } from '../../test/fetchMock'
import CatalogView from './CatalogView.vue'
import { catalogApi } from './catalogApi'
import type { SearchResponse } from '../../api/types'

afterEach(() => { document.body.innerHTML = ''; vi.unstubAllGlobals(); vi.restoreAllMocks() })

async function mountAt(path = '/catalog') {
  vi.stubGlobal('visualViewport', {
    addEventListener: vi.fn(),
    removeEventListener: vi.fn(),
    width: 1024,
    height: 768,
    offsetLeft: 0,
    offsetTop: 0,
  })
  vi.stubGlobal('ResizeObserver', class {
    observe() {}
    unobserve() {}
    disconnect() {}
  })
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/catalog', component: CatalogView }] })
  await router.push(path)
  await router.isReady()
  return mount(CatalogView, { global: { plugins: [router, createVuetify()], stubs: { RouterLink: RouterLinkStub } } })
}

const item = (id: number, schema: string, name: string, sourceName: string): SearchResponse['items'][number] => ({
  id, sourceId: `s${id}`, sourceName, schema, name, qualifiedName: `${schema}.${name}`, kind: 'table', status: 'active', summary: null, columnCount: 3,
  descriptionStatus: 'undocumented', isIgnored: false, summarySource: 'native',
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
    await w.get('button[aria-label="Filtrer Documentation"]').trigger('click')
    await flushPromises()
    await w.findComponent({ name: 'VSelect' }).setValue('undocumented')
    await w.get('.catalog-table-toolbar__apply').trigger('click')
    await flushPromises()
    expect(String(f.mock.calls.at(-1)![0])).toContain('filter=undocumented')
    expect(w.text()).toContain('page 1 / 3')
    await w.findAll('nav button')[1].trigger('click')
    await flushPromises()
    expect(String(f.mock.calls.at(-1)![0])).toContain('page=2')
  })

  it('keeps column filters accessible after an empty result and starts again on page one', async () => {
    const f = mockFetch((url) => {
      if (url === '/api/sources') return { body: [] }
      if (url.startsWith('/api/catalog/search')) return { body: { items: [], total: 0, page: 1, pageSize: 25 } }
    })
    const w = await mountAt()
    await flushPromises()
    expect(w.find('button[aria-label="Filtrer Objet"]').exists()).toBe(true)
    expect(w.find('.catalog-filter-panel').exists()).toBe(false)
    expect(w.text()).toContain('Aucun objet ne correspond')
    await w.get('button[aria-label="Filtrer Objet"]').trigger('click')
    await flushPromises()
    await w.findAllComponents({ name: 'VTextField' })[1].setValue('sales')
    expect(w.text()).toContain('Filtres modifies')
    await w.get('.catalog-table-toolbar__apply').trigger('click')
    await flushPromises()
    expect(String(f.mock.calls.at(-1)![0])).toContain('schemaContains=sales')
    expect(String(f.mock.calls.at(-1)![0])).toContain('page=1')
    expect(String(f.mock.calls.at(-1)![0])).not.toContain('sort=')
    expect(w.find('button[aria-label="Filtrer Objet"]').exists()).toBe(true)
  })

  it('returns to the first page when a column filter is applied', async () => {
    const f = mockFetch((url) => {
      if (url === '/api/sources') return { body: [] }
      if (url.startsWith('/api/catalog/search')) {
        const page = Number(new URL(url, 'http://localhost').searchParams.get('page'))
        return { body: { items: [item(page, 'sales', `table${page}`, 'A')], total: 60, page, pageSize: 25 } }
      }
    })
    const w = await mountAt()
    await flushPromises()
    await w.findAll('nav button')[1].trigger('click')
    await flushPromises()
    expect(w.text()).toContain('Page 2 / 3')
    await w.get('button[aria-label="Filtrer Objet"]').trigger('click')
    await flushPromises()
    await w.findAllComponents({ name: 'VTextField' })[1].setValue('sales')
    await w.get('.catalog-table-toolbar__apply').trigger('click')
    await flushPromises()
    expect(String(f.mock.calls.at(-1)![0])).toContain('page=1')
    expect(String(f.mock.calls.at(-1)![0])).toContain('schemaContains=sales')
    expect(w.text()).toContain('Page 1 / 3')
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

  it('sorts the whole filtered catalogue and resets the filters and sort independently', async () => {
    const f = mockFetch((url) => {
      if (url === '/api/sources') return { body: [] }
      if (url.startsWith('/api/catalog/search')) return { body: { items: [item(1, 's', 'a', 'A')], total: 1, page: 1, pageSize: 25 } }
    })
    const w = await mountAt()
    await flushPromises()
    await w.get('button[aria-label="Filtrer Objet"]').trigger('click')
    await flushPromises()
    await w.findAllComponents({ name: 'VTextField' })[1].setValue('s')
    await w.get('.catalog-table-toolbar__apply').trigger('click')
    await flushPromises()
    const columns = w.findAll('th').find(header => header.text().includes('Colonnes'))!
    await columns.trigger('click')
    await flushPromises()
    expect(String(f.mock.calls.at(-1)![0])).toContain('schemaContains=s')
    expect(String(f.mock.calls.at(-1)![0])).toContain('sort=columns&direction=asc')
    expect(w.find('th[aria-sort="ascending"]').text()).toContain('Colonnes')
    await columns.trigger('click')
    await flushPromises()
    expect(String(f.mock.calls.at(-1)![0])).toContain('direction=desc')
    await w.findAll('button').find(button => button.text() === 'Reinitialiser les filtres')!.trigger('click')
    await flushPromises()
    expect(String(f.mock.calls.at(-1)![0])).not.toContain('schemaContains=')
    expect(String(f.mock.calls.at(-1)![0])).toContain('sort=columns')
    await w.findAll('button').find(button => button.text() === 'Reinitialiser le tri')!.trigger('click')
    await flushPromises()
    expect(String(f.mock.calls.at(-1)![0])).not.toContain('sort=')
  })

  it('does not display an older response after a newer search', async () => {
    mockFetch((url) => {
      if (url === '/api/sources') return { body: [] }
      if (url.startsWith('/api/catalog/search')) return { body: { items: [], total: 0, page: 1, pageSize: 25 } }
    })
    const w = await mountAt()
    await flushPromises()
    let resolveOld!: (result: SearchResponse) => void
    const old = new Promise<SearchResponse>(resolve => { resolveOld = resolve })
    vi.spyOn(catalogApi, 'search')
      .mockReturnValueOnce(old)
      .mockResolvedValueOnce({ items: [item(2, 's', 'new', 'A')], total: 1, page: 1, pageSize: 25 })
    await w.get('button[aria-label="Filtrer Objet"]').trigger('click')
    await flushPromises()
    await w.findAllComponents({ name: 'VTextField' })[0].setValue('ancien')
    await w.get('.catalog-table-toolbar__apply').trigger('click')
    await w.get('button[aria-label="Filtrer Objet"]').trigger('click')
    await flushPromises()
    await w.findAllComponents({ name: 'VTextField' })[0].setValue('nouveau')
    await w.get('.catalog-table-toolbar__apply').trigger('click')
    await flushPromises()
    resolveOld({ items: [item(1, 's', 'old', 'A')], total: 1, page: 1, pageSize: 25 })
    await flushPromises()
    expect(w.text()).toContain('s.new')
    expect(w.text()).not.toContain('s.old')
  })
})
