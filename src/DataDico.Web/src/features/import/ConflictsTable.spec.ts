import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { mockFetch } from '../../test/fetchMock'
import ConflictsTable from './ConflictsTable.vue'

describe('ConflictsTable', () => {
  it('shows local and incoming and submits an explicit replacement', async () => {
    const conflict = {
      id: 'c17', target: { type: 'column', schema: 'sales', object: 'orders', column: 'status' },
      local: { description: 'Etat local' }, incoming: { description: 'Etat importe' },
      differences: ['description'], choice: 'keep-local',
    }
    const fetch = mockFetch((url, init) => {
      if (url.includes('/conflicts')) return { body: { items: [conflict], total: 1, page: 1, pageSize: 50, previewVersion: 1 } }
      if (init?.method === 'PUT') return { body: { previewId: 'p', previewVersion: 2 } }
      return undefined
    })
    const wrapper = mount(ConflictsTable, { props: { previewId: 'p' } })
    await flushPromises()
    expect(wrapper.text()).toContain('Etat local')
    expect(wrapper.text()).toContain('Etat importe')
    const replace = wrapper.findAll('input[type="radio"]').find(input => input.attributes('value') === 'replace')!
    await replace.setValue()
    await flushPromises()
    const call = fetch.mock.calls.find(call => call[1]?.method === 'PUT')!
    expect(JSON.parse(call[1]!.body as string).items).toEqual([{ id: 'c17', choice: 'replace' }])
    expect(wrapper.emitted('resolved')).toHaveLength(1)
  })
})
