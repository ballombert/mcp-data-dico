import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { mockFetch } from '../../test/fetchMock'
import DiffTable from './DiffTable.vue'

describe('DiffTable', () => {
  it('filters and sorts the complete stored diff before pagination and keeps global totals distinct', async () => {
    const fetch = mockFetch(url => {
      if (url.includes('/changes/rows')) {
        return { body: { items: [], total: 0, page: 1, pageSize: 25, previewVersion: 1 } }
      }
      if (url.includes('/changes')) {
        return {
          body: {
            items: [{
              change: 'modified', schema: 'sales', name: 'orders', kind: 'table', details: [],
              annotated: false, changes: [], relationCount: 0,
            }],
            total: 1, page: 1, pageSize: 25, previewVersion: 1,
          },
        }
      }
      return undefined
    })
    const wrapper = mount(DiffTable, {
      props: {
        previewId: 'p',
        diff: {
          added: 2, modified: 1, retired: 0, reactivated: 0, unchanged: 9, renamed: 0,
          items: [], truncated: true,
        },
      },
    })
    await flushPromises()
    expect(wrapper.text()).toContain("Totaux globaux de l'aperçu")
    expect(wrapper.text()).toContain('tronqué à 500')
    expect(fetch.mock.calls.some(call =>
      String(call[0]).includes('/changes?') && String(call[0]).includes('direction=asc'))).toBe(false)

    await wrapper.get('button[aria-label="Filtrer Nature du changement"]').trigger('click')
    await wrapper.get('th select').setValue('modified')
    await wrapper.get('th form').trigger('submit')
    await flushPromises()
    expect(fetch.mock.calls.some(call => String(call[0]).includes('change=modified'))).toBe(true)
    await wrapper.findAll('th')[1].get('button:not([aria-label])').trigger('click')
    await flushPromises()
    expect(fetch.mock.calls.some(call => String(call[0]).includes('sort=object'))).toBe(true)
    await wrapper.findAll('button').find(button => button.text() === 'Réinitialiser les filtres')!.trigger('click')
    await flushPromises()
    expect(String(fetch.mock.calls.at(-1)![0])).toContain('sort=object')
    expect(String(fetch.mock.calls.at(-1)![0])).not.toContain('change=modified')
    await wrapper.findAll('button').find(button => button.text() === 'Réinitialiser le tri')!.trigger('click')
    await flushPromises()
    expect(String(fetch.mock.calls.at(-1)![0])).not.toContain('sort=')
  })

  it('refreshes paged changes when the preview changes without changing its id', async () => {
    let name = 'before'
    const fetch = mockFetch(url => {
      if (url.includes('/changes/rows')) return { body: { items: [], total: 0, page: 1, pageSize: 25, previewVersion: 1 } }
      if (url.includes('/changes')) return { body: {
        items: [{ change: 'renamed', schema: 's', name, kind: 'table', from: { schema: 's', name: 'old' }, details: [], annotated: false, changes: [], relationCount: 0 }],
        total: 1, page: 1, pageSize: 25, previewVersion: 1,
      } }
      return undefined
    })
    const diff = { added: 0, modified: 0, retired: 0, reactivated: 0, unchanged: 0, renamed: 1, items: [], truncated: false }
    const wrapper = mount(DiffTable, { props: { previewId: 'p', diff } })
    await flushPromises()
    expect(wrapper.text()).toContain('s.old → s.before')
    name = 'after'
    await wrapper.setProps({ diff: { ...diff } })
    await flushPromises()
    expect(wrapper.text()).toContain('s.old → s.after')
    expect(fetch.mock.calls.filter(call => String(call[0]).includes('/changes?')).length).toBe(2)
  })

  it('combines header filters on the server, resets the page and keeps controls for empty results', async () => {
    const fetch = mockFetch(url => {
      const params = new URL(url, 'http://localhost').searchParams
      return { body: { items: [], total: params.has('search') ? 0 : 50, page: Number(params.get('page')), pageSize: 25, previewVersion: 1 } }
    })
    const diff = { added: 50, modified: 0, retired: 0, reactivated: 0, unchanged: 0, items: [], truncated: false }
    const wrapper = mount(DiffTable, { props: { previewId: 'p', diff } })
    await flushPromises()
    await wrapper.findAll('button').find(button => button.text() === 'Suivant')!.trigger('click')
    await flushPromises()
    expect(String(fetch.mock.calls.at(-1)![0])).toContain('page=2')
    await wrapper.get('button[aria-label="Filtrer Objet"]').trigger('click')
    await wrapper.get('th input').setValue('aucun')
    await wrapper.get('th form').trigger('submit')
    await flushPromises()
    expect(String(fetch.mock.calls.at(-1)![0])).toContain('page=1')
    expect(wrapper.text()).toContain('Aucun changement ne correspond aux filtres')
    expect(wrapper.text()).toContain('Filtre : aucun')
    expect(wrapper.get('nav').text()).toContain('Page 1 / 1')
    expect(wrapper.get('nav button:last-child').attributes('disabled')).toBeDefined()
    await wrapper.get('button[aria-label="Filtrer Type"]').trigger('click')
    await wrapper.get('th input').setValue('table')
    await wrapper.get('th form').trigger('submit')
    await flushPromises()
    const params = new URL(String(fetch.mock.calls.at(-1)![0]), 'http://localhost').searchParams
    expect(params.get('search')).toBe('aucun')
    expect(params.get('kind')).toBe('table')
  })

  it('ignores a stale response after a newer header filter', async () => {
    const pending: ((response: Response) => void)[] = []
    vi.stubGlobal('fetch', vi.fn(() => new Promise<Response>(resolve => pending.push(resolve))))
    const diff = { added: 1, modified: 0, retired: 0, reactivated: 0, unchanged: 0, items: [], truncated: false }
    const wrapper = mount(DiffTable, { props: { previewId: 'p', diff } })
    await wrapper.get('button[aria-label="Filtrer Objet"]').trigger('click')
    await wrapper.get('th input').setValue('recent')
    await wrapper.get('th form').trigger('submit')
    const response = (name: string) => new Response(JSON.stringify({
      items: [{ change: 'added', schema: 's', name, kind: 'table', details: [] }],
      total: 1, page: 1, pageSize: 25, previewVersion: 1,
    }), { status: 200, headers: { 'Content-Type': 'application/json' } })
    pending[1](response('recent'))
    await flushPromises()
    pending[0](response('ancien'))
    await flushPromises()
    expect(wrapper.text()).toContain('s.recent')
    expect(wrapper.text()).not.toContain('s.ancien')
  })
})
