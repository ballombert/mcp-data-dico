import { flushPromises, mount, RouterLinkStub } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { Operation } from '../../api/types'
import { mockFetch } from '../../test/fetchMock'
import OperationDetail from './OperationDetail.vue'

afterEach(() => vi.unstubAllGlobals())

const base: Operation = {
  id: 'op1', kind: 'extraction', sourceId: 's', sourceName: 'Ventes', state: 'succeeded', step: null,
  counters: { objects: 2, columns: 5 }, startedAt: '2026-01-01T00:00:00Z', endedAt: '2026-01-01T00:00:01Z',
  error: null, correlationId: 'c', snapshotAvailable: true, snapshotComplete: false, warnings: ['schema x invisible'],
}

describe('OperationDetail', () => {
  it('flags an incomplete snapshot', async () => {
    mockFetch(() => ({ body: base }))
    const w = mount(OperationDetail, { props: { id: 'op1' }, global: { stubs: { RouterLink: RouterLinkStub } } })
    await flushPromises()
    expect(w.find('[data-test=incomplete]').exists()).toBe(true)
    expect(w.find('[data-test=download]').exists()).toBe(true)
  })

  it('shows failure with step and never offers a snapshot', async () => {
    mockFetch(() => ({
      body: { ...base, state: 'failed', snapshotAvailable: false, snapshotComplete: null, error: { code: 'timeout', message: 'Delai depasse', step: 'reading-columns' } },
    }))
    const w = mount(OperationDetail, { props: { id: 'op1' }, global: { stubs: { RouterLink: RouterLinkStub } } })
    await flushPromises()
    expect(w.find('[data-test=state]').text()).toBe('failed')
    expect(w.find('[data-test=op-error]').text()).toContain('reading-columns')
    expect(w.find('[data-test=download]').exists()).toBe(false)
  })
})
