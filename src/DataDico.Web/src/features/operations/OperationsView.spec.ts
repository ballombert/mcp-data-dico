import { flushPromises, mount, RouterLinkStub } from '@vue/test-utils'
import { afterEach, expect, it, vi } from 'vitest'
import { mockFetch } from '../../test/fetchMock'
import OperationsView from './OperationsView.vue'

afterEach(() => vi.unstubAllGlobals())

it('combines source and state filters and sorts numeric counts', async () => {
  mockFetch((url) => url === '/api/operations' ? { body: [
    { id: 'a', sourceName: 'CRM', state: 'succeeded', startedAt: '2026-01-01T00:00:00Z', counters: { objects: 10 } },
    { id: 'b', sourceName: 'CRM', state: 'succeeded', startedAt: '2026-01-02T00:00:00Z', counters: { objects: 2 } },
    { id: 'c', sourceName: 'ERP', state: 'failed', startedAt: '2026-01-03T00:00:00Z', counters: { objects: 3 } },
  ] } : undefined)
  const w = mount(OperationsView, { global: { stubs: { RouterLink: RouterLinkStub } } })
  await flushPromises()
  await w.get('button[aria-label="Filtrer source"]').trigger('click')
  await w.find('input').setValue('crm')
  await w.get('button[aria-label="Filtrer etat"]').trigger('click')
  await w.find('select').setValue('succeeded')
  expect(w.findAll('tbody tr')).toHaveLength(2)
  await w.findAll('th button').find(button => button.text().includes('Objets'))!.trigger('click')
  expect(w.findAll('tbody tr')[0]!.findComponent(RouterLinkStub).props('to')).toBe('/operations/b')
  expect(w.find('th[aria-sort="ascending"]').text()).toContain('Objets')
})

it('paginates filtered sorted operations and resets page without resetting filters', async () => {
  mockFetch((url) => url === '/api/operations' ? { body: Array.from({ length: 32 }, (_, i) => ({
    id: String(i), sourceName: i < 30 ? 'CRM' : 'ERP', state: 'succeeded',
    startedAt: '2026-01-01T00:00:00Z', counters: { objects: i },
  })) } : undefined)
  const w = mount(OperationsView, { global: { stubs: { RouterLink: RouterLinkStub } } })
  await flushPromises()
  await w.get('nav button:last-child').trigger('click')
  await w.findAll('button').find(b => b.text() === 'Reinitialiser les filtres')!.trigger('click')
  expect(w.find('nav').text()).toContain('Page 1 / 2')
  await w.get('nav button:last-child').trigger('click')
  await w.findAll('button').find(b => b.text() === 'Reinitialiser le tri')!.trigger('click')
  expect(w.find('nav').text()).toContain('Page 1 / 2')
  await w.get('button[aria-label="Filtrer source"]').trigger('click')
  await w.get('input').setValue('CRM')
  await w.get('nav button:last-child').trigger('click')
  expect(w.findAll('tbody tr')).toHaveLength(5)
  await w.findAll('th button').find(b => b.text().includes('Objets'))!.trigger('click')
  await w.findAll('th button').find(b => b.text().includes('Objets'))!.trigger('click')
  expect(w.find('nav').text()).toContain('Page 1 / 2')
  expect(w.find('tbody tr').findComponent(RouterLinkStub).props('to')).toBe('/operations/29')
  expect(w.text()).toContain('30 operation(s)')
  await w.findAll('button').find(b => b.text() === 'Reinitialiser le tri')!.trigger('click')
  expect(w.find('tbody tr').findComponent(RouterLinkStub).props('to')).toBe('/operations/0')
  expect(w.get('input').element.value).toBe('CRM')
})
