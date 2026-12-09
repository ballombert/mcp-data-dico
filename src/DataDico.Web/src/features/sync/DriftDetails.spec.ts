import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { mockFetch } from '../../test/fetchMock'
import DriftDetails from './DriftDetails.vue'

describe('DriftDetails', () => {
  it('filters structured changes and pages sortable rows from the complete preview', async () => {
    const fetch = mockFetch(url => {
      if (!url.includes('/changes/rows')) return undefined
      return {
        body: {
          items: [{
            schema: 'sales', name: 'orders', kind: 'table', change: 'column-type-changed',
            column: 'amount', before: 'decimal(10,2)', after: 'decimal(12,2)', annotated: true, truncated: false,
          }],
          total: 1, page: 1, pageSize: 25, previewVersion: 1,
        },
      }
    })
    const wrapper = mount(DriftDetails, { props: { previewId: 'p' } })
    await flushPromises()

    await wrapper.get('button[aria-label="Filtrer Colonne"]').trigger('click')
    await wrapper.get('th input[type="search"]').setValue('amount')
    await wrapper.get('th form').trigger('submit')
    await flushPromises()
    expect(fetch.mock.calls.some(call => String(call[0]).includes('column=amount'))).toBe(true)
    await wrapper.findAll('th')[2].get('button:not([aria-label])').trigger('click')
    await flushPromises()
    expect(fetch.mock.calls.some(call => String(call[0]).includes('sort=column'))).toBe(true)
    expect(wrapper.text()).toContain('decimal(12,2)')
    expect(wrapper.findAll('th')[2].attributes('aria-sort')).toBe('ascending')
  })

  it('combines annotation and change filters and clears them from the headers', async () => {
    const fetch = mockFetch(() => ({ body: { items: [], total: 0, page: 1, pageSize: 25, previewVersion: 1 } }))
    const wrapper = mount(DriftDetails, { props: { previewId: 'p' } })
    await flushPromises()
    await wrapper.get('button[aria-label="Filtrer Annotation"]').trigger('click')
    await wrapper.get('th select').setValue('true')
    await wrapper.get('th form').trigger('submit')
    await flushPromises()
    await wrapper.get('button[aria-label="Filtrer Nature du changement"]').trigger('click')
    await wrapper.get('th select').setValue('column-added')
    await wrapper.get('th form').trigger('submit')
    await flushPromises()
    const params = new URL(String(fetch.mock.calls.at(-1)![0]), 'http://localhost').searchParams
    expect(params.get('annotatedOnly')).toBe('true')
    expect(params.get('change')).toBe('column-added')
    expect(wrapper.text()).toContain('Seulement les éléments annotés')
    await wrapper.get('button[aria-label="Filtrer Annotation : Seulement les éléments annotés"]').trigger('click')
    await wrapper.findAll('th form button').find(button => button.text() === 'Effacer')!.trigger('click')
    await flushPromises()
    const cleared = new URL(String(fetch.mock.calls.at(-1)![0]), 'http://localhost').searchParams
    expect(cleared.get('annotatedOnly')).toBe('false')
    expect(cleared.get('change')).toBe('column-added')
  })
})
