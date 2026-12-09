import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, expect, it, vi } from 'vitest'
import { createVuetify } from 'vuetify'
import { mockFetch } from '../../test/fetchMock'
import SourcesView from './SourcesView.vue'

afterEach(() => { document.body.innerHTML = ''; vi.unstubAllGlobals() })

Object.defineProperty(globalThis, 'visualViewport', {
  configurable: true,
  value: {
    addEventListener: vi.fn(),
    removeEventListener: vi.fn(),
    width: 1024,
    height: 768,
    offsetLeft: 0,
    offsetTop: 0,
  },
})
Object.defineProperty(globalThis, 'ResizeObserver', {
  configurable: true,
  value: class {
    observe() {}
    unobserve() {}
    disconnect() {}
  },
})

function mountSources() {
  return mount(SourcesView, { global: { plugins: [createVuetify()], stubs: { ExportDictionaryButton: true, AnnotationEditor: true } } })
}

async function openNameFilter(w: ReturnType<typeof mount>) {
  await w.get('button[aria-label="Filtrer Nom ou cle"]').trigger('click')
  await flushPromises()
  return w.findComponent({ name: 'VTextField' })
}

it('filters and sorts sources without changing their actions', async () => {
  mockFetch((url) => url === '/api/sources' ? { body: [
    { id: '1', key: 'one', displayName: 'Alpha', engine: 'mysql', connectionStatus: 'not-configured', objectCount: 10, lastImportedAt: null },
    { id: '2', key: 'two', displayName: 'Bêta', engine: 'sqlserver', connectionStatus: 'configured', objectCount: 2, lastImportedAt: '2026-01-01T00:00:00Z' },
  ] } : undefined)
  const w = mountSources()
  await flushPromises()
  await w.findAll('th').find(header => header.text().includes('Objets'))!.trigger('click')
  expect(w.findAll('tbody tr')[0]!.text()).toContain('Bêta')
  await (await openNameFilter(w)).setValue('BÊTA')
  expect(w.findAll('tbody tr')).toHaveLength(1)
  expect(w.find('th[aria-sort="ascending"]').text()).toContain('Objets')
  expect(w.text()).toContain('1 source(s)')
  expect(w.find('tbody button').text()).toBe('Modifier')
  await w.findAll('button').find(button => button.text() === 'Reinitialiser les filtres')!.trigger('click')
  expect(w.findAll('tbody tr')).toHaveLength(2)
})

it('renders a source and its expandable description row', async () => {
  mockFetch((url) => url === '/api/sources' ? { body: [
    { id: '1', key: 'mysql-key', displayName: 'mysql', engine: 'mysql', connectionStatus: 'not-configured', objectCount: 6, lastImportedAt: null },
  ] } : undefined)
  const w = mountSources()
  await flushPromises()
  expect(w.find('tbody tr').text()).toContain('mysql')
  await w.findAll('tbody button').find(button => button.text() === 'Description')!.trigger('click')
  expect(w.findAll('tbody tr')).toHaveLength(2)
  expect(w.find('annotation-editor-stub').attributes('id')).toBe('1')
  await w.findAll('tbody button').find(button => button.text() === 'Description')!.trigger('click')
  expect(w.findAll('tbody tr')).toHaveLength(1)
})

it('filters and sorts all sources before paging and keeps header controls on no matches', async () => {
  mockFetch((url) => url === '/api/sources' ? { body: Array.from({ length: 31 }, (_, i) => ({
    id: String(i), key: `key${i}`, displayName: `Source ${String(i).padStart(2, '0')}`,
    engine: 'mysql', connectionStatus: 'not-configured', objectCount: i, lastImportedAt: null,
  })) } : undefined)
  const w = mountSources()
  await flushPromises()
  await w.findAll('th').find(header => header.text().includes('Objets'))!.trigger('click')
  await w.findAll('th').find(header => header.text().includes('Objets'))!.trigger('click')
  expect(w.find('tbody tr').text()).toContain('Source 30')
  await w.get('nav button:last-child').trigger('click')
  expect(w.find('nav').text()).toContain('Page 2 / 2')
  expect(w.find('tbody tr').text()).toContain('Source 05')
  const nameFilter = await openNameFilter(w)
  await nameFilter.setValue('key2')
  expect(w.text()).toContain('11 source(s)')
  expect(w.find('nav').text()).toContain('Page 1 / 1')
  expect(w.find('tbody tr').text()).toContain('Source 29')
  await nameFilter.setValue('aucun')
  expect(w.text()).toContain('Aucune source ne correspond.')
  expect(w.find('table').exists()).toBe(true)
  expect(w.get('nav').text()).toContain('Page 1 / 1')
  expect(w.get('nav button:last-child').attributes('disabled')).toBeDefined()
  await nameFilter.get('input').trigger('keydown.esc')
  expect(w.get('button[aria-label="Filtrer Nom ou cle"]').attributes('aria-expanded')).toBe('false')
  expect(w.find('th[aria-sort="descending"]').text()).toContain('Objets')
})
