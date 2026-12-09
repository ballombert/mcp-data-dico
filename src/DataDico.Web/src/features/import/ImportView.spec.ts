import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import { createVuetify } from 'vuetify'
import { mockFetch } from '../../test/fetchMock'
import ImportView from './ImportView.vue'

afterEach(() => vi.unstubAllGlobals())

it('preserves previewing an operation from its existing import link', async () => {
  vi.stubGlobal('ResizeObserver', class {
    observe() {}
    unobserve() {}
    disconnect() {}
  })
  const fetch = mockFetch(url => url === '/api/imports/preview' ? { body: {
    status: 'source-resolution-required',
    document: { sourceName: 'Ventes', engine: 'mysql', kind: 'technical-snapshot', schemas: ['sales'], objectCount: 1, complete: false, sourceKey: 'key' },
    candidates: [], warnings: [],
  } } : undefined)
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/import', component: ImportView }] })
  await router.push('/import?operation=op-1')
  await router.isReady()
  const wrapper = mount(ImportView, { global: { plugins: [router, createVuetify()] } })
  await flushPromises()
  const call = fetch.mock.calls.find(([url]) => url === '/api/imports/preview')
  expect(JSON.parse(String(call![1]?.body))).toEqual({ snapshotOperationId: 'op-1' })
  expect(wrapper.text()).toContain('Ventes')
})
