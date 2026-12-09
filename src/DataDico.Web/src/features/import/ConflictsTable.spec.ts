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
    expect(JSON.parse(call[1]!.body as string)).toEqual({ previewVersion: 1, all: 'replace', items: [] })
    expect(wrapper.emitted('resolved')).toHaveLength(1)
  })

  it('filters and sorts on the server while disclosing global bulk-action scope', async () => {
    const fetch = mockFetch(url => {
      if (url.includes('/conflicts')) {
        return { body: { items: [], total: 0, page: 1, pageSize: 20, previewVersion: 1 } }
      }
      return undefined
    })
    const wrapper = mount(ConflictsTable, { props: { previewId: 'p' } })
    await flushPromises()

    expect(fetch.mock.calls.some(call => String(call[0]).includes('direction=asc'))).toBe(false)
    await wrapper.get('button[aria-label="Filtrer Cible"]').trigger('click')
    await wrapper.get('th input[type="search"]').setValue('Orders')
    await wrapper.get('th form').trigger('submit')
    await flushPromises()
    expect(fetch.mock.calls.some(call => String(call[0]).includes('target=Orders'))).toBe(true)
    expect(wrapper.text()).toContain('y compris ceux masqués par les filtres ou la pagination')

    await wrapper.get('th button:not([aria-label])').trigger('click')
    await flushPromises()
    expect(fetch.mock.calls.some(call => String(call[0]).includes('sort=target'))).toBe(true)
    expect(wrapper.get('th').attributes('aria-sort')).toBe('ascending')
  })

  it('sends the existing global choice action without restricting it to the visible page', async () => {
    const conflict = {
      id: 'c17', target: { type: 'column', schema: 'sales', object: 'orders', column: 'status' },
      local: {}, incoming: {}, differences: ['description'], choice: 'keep-local',
    }
    const fetch = mockFetch((url, init) => {
      if (url.includes('/conflicts')) return { body: { items: [conflict], total: 1, page: 1, pageSize: 20, previewVersion: 1 } }
      if (init?.method === 'PUT') return { body: { previewId: 'p', previewVersion: 2 } }
      return undefined
    })
    const wrapper = mount(ConflictsTable, { props: { previewId: 'p' } })
    await flushPromises()
    await wrapper.findAll('button').find(button => button.text() === 'Tout conserver')!.trigger('click')
    await flushPromises()

    const call = fetch.mock.calls.find(call => call[1]?.method === 'PUT')!
    expect(JSON.parse(call[1]!.body as string)).toEqual({ previewVersion: 1, all: 'keep-local', items: [] })
  })

  it('keeps a single exception after a global replacement even with more than 5000 conflicts', async () => {
    const conflicts = Array.from({ length: 5001 }, (_, index) => ({
      id: `c${index}`, target: { type: 'column', schema: 'sales', object: 'orders', column: `c${index}` },
      local: {}, incoming: {}, differences: [], choice: 'replace',
    }))
    const fetch = mockFetch((url, init) => {
      if (url.includes('/conflicts')) {
        const params = new URL(url, 'http://localhost').searchParams
        const size = Number(params.get('pageSize'))
        const page = Number(params.get('page'))
        return { body: { items: conflicts.slice((page - 1) * size, page * size), total: conflicts.length, page, pageSize: size, previewVersion: 1 } }
      }
      if (init?.method === 'PUT') return { body: { previewId: 'p', previewVersion: 2 } }
      return undefined
    })
    const wrapper = mount(ConflictsTable, { props: { previewId: 'p' } })
    await flushPromises()
    await wrapper.find('input[type="radio"][value="keep-local"]').setValue()
    await flushPromises()
    const call = fetch.mock.calls.find(call => call[1]?.method === 'PUT')!
    expect(JSON.parse(call[1]!.body as string)).toEqual({ previewVersion: 1, all: 'replace', items: [{ id: 'c0', choice: 'keep-local' }] })
  })

  it('disables resolutions when the full conflict list cannot be loaded', async () => {
    const fetch = mockFetch(() => ({ status: 500, body: { code: 'failed', detail: 'Chargement impossible.' } }))
    const wrapper = mount(ConflictsTable, { props: { previewId: 'p' } })
    await flushPromises()
    expect(wrapper.text()).toContain('Chargement impossible.')
    expect(wrapper.findAll('button').find(button => button.text() === 'Tout remplacer')!.attributes('disabled')).toBeDefined()
    expect(fetch.mock.calls.some(call => call[1]?.method === 'PUT')).toBe(false)
  })

  it('blocks further resolutions when the preview changed concurrently', async () => {
    mockFetch((url, init) => {
      if (url.includes('/conflicts')) return { body: {
        items: [{ id: 'c1', target: { type: 'object', schema: 's', object: 'o' }, local: {}, incoming: {}, differences: [], choice: 'keep-local' }],
        total: 1, page: 1, pageSize: 20, previewVersion: 1,
      } }
      if (init?.method === 'PUT') return { status: 409, body: { code: 'preview-changed', detail: 'Aperçu modifié.' } }
      return undefined
    })
    const wrapper = mount(ConflictsTable, { props: { previewId: 'p' } })
    await flushPromises()
    await wrapper.find('input[type="radio"][value="replace"]').setValue()
    await flushPromises()
    expect(wrapper.text()).toContain('preview-changed')
    expect(wrapper.findAll('button').find(button => button.text() === 'Tout remplacer')!.attributes('disabled')).toBeDefined()
  })

  it('preserves hidden conflict choices when resolving a filtered row', async () => {
    const conflicts = ['a', 'b'].map((id, index) => ({
      id, target: { type: 'object', schema: 's', object: id }, local: {}, incoming: {}, differences: [],
      choice: index === 0 ? 'replace' : 'keep-local',
    }))
    let version = 1
    const fetch = mockFetch((url, init) => {
      if (init?.method === 'PUT') {
        version = 2
        return { body: { previewId: 'p', previewVersion: version } }
      }
      if (url.includes('/conflicts')) {
        const params = new URL(url, 'http://localhost').searchParams
        const items = params.get('target') ? conflicts.filter(item => item.target.object === 'b') : conflicts
        return { body: { items, total: items.length, page: 1, pageSize: 20, previewVersion: version } }
      }
      return undefined
    })
    const wrapper = mount(ConflictsTable, { props: { previewId: 'p' } })
    await flushPromises()
    await wrapper.get('button[aria-label="Filtrer Cible"]').trigger('click')
    await wrapper.get('th input').setValue('b')
    await wrapper.get('th form').trigger('submit')
    await flushPromises()
    await wrapper.get('input[type="radio"][value="replace"]').setValue()
    await flushPromises()
    const call = fetch.mock.calls.find(call => call[1]?.method === 'PUT')!
    expect(JSON.parse(call[1]!.body as string)).toEqual({ previewVersion: 1, all: 'replace', items: [] })
  })

  it('blocks resolutions if filtering reveals another preview version', async () => {
    let version = 1
    mockFetch(() => ({ body: {
      items: [{ id: 'a', target: { type: 'object', schema: 's', object: 'a' }, local: {}, incoming: {}, differences: [], choice: 'keep-local' }],
      total: 1, page: 1, pageSize: 20, previewVersion: version,
    } }))
    const wrapper = mount(ConflictsTable, { props: { previewId: 'p' } })
    await flushPromises()
    version = 2
    await wrapper.get('button[aria-label="Filtrer Cible"]').trigger('click')
    await wrapper.get('th input').setValue('a')
    await wrapper.get('th form').trigger('submit')
    await flushPromises()
    expect(wrapper.text()).toContain("L'aperçu a changé")
    expect(wrapper.findAll('button').find(button => button.text() === 'Tout remplacer')!.attributes('disabled')).toBeDefined()
  })
})
