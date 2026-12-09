import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { createVuetify } from 'vuetify'
import { mockFetch } from '../../test/fetchMock'
import DomainsView from './DomainsView.vue'

afterEach(() => vi.unstubAllGlobals())

function mountView() {
  vi.stubGlobal('ResizeObserver', class {
    observe() {}
    unobserve() {}
    disconnect() {}
  })
  return mount(DomainsView, {
    global: {
      plugins: [createVuetify()],
      stubs: { VDialog: { props: ['modelValue'], template: '<div v-if="modelValue" role="dialog"><slot /></div>' } },
    },
  })
}

describe('Domaines', () => {
  it('creates a root without a parent and submits its description', async () => {
    const fetch = mockFetch((url, init) => {
      if (url === '/api/domains/' && init?.method === 'POST') return { body: {} }
      if (url === '/api/domains/') return { body: [] }
    })
    const wrapper = mountView()
    await flushPromises()
    expect(wrapper.find('[role="dialog"]').exists()).toBe(false)
    await wrapper.findAll('button').find(button => button.text() === 'Créer un domaine')!.trigger('click')
    await wrapper.findAllComponents({ name: 'VTextField' }).find(field => field.props('label') === 'Nom')!.get('input').setValue('Finance')
    await wrapper.get('textarea').setValue('Comptes')
    await wrapper.findAll('button').find(button => button.text() === 'Créer')!.trigger('click')
    await flushPromises()
    const call = fetch.mock.calls.find(([, init]) => init?.method === 'POST')
    expect(call).toBeDefined()
    expect(JSON.parse(String(call![1]?.body))).toMatchObject({
      name: 'Finance', description: 'Comptes', parentId: null,
    })
    expect(wrapper.find('[role="dialog"]').exists()).toBe(false)
  })

  it('discards a cancelled creation and opens editing in the same dialog', async () => {
    mockFetch(url => url === '/api/domains/' ? { body: [{
      id: '1', key: 'a', name: 'Finance', description: 'Comptes', icon: 'mdi-bank',
      color: '#226B66', parentId: null, version: 1, directObjectCount: 0, children: [],
    }] } : undefined)
    const wrapper = mountView()
    await flushPromises()
    await wrapper.get('button[aria-label="Modifier Finance"]').trigger('click')
    expect(wrapper.get('[role="dialog"]').text()).toContain('Modifier le domaine')
    expect((wrapper.get('textarea').element as HTMLTextAreaElement).value).toBe('Comptes')
    await wrapper.findAll('button').find(button => button.text() === 'Annuler')!.trigger('click')
    await wrapper.findAll('button').find(button => button.text() === 'Créer un domaine')!.trigger('click')
    expect((wrapper.get('textarea').element as HTMLTextAreaElement).value).toBe('')
    expect(wrapper.get('[role="dialog"]').text()).toContain('Créer un domaine')
  })

  it('opens and cancels the merge dialog without sending a request', async () => {
    const fetch = mockFetch(url => url === '/api/domains/' ? { body: [] } : undefined)
    const wrapper = mountView()
    await flushPromises()
    await wrapper.findAll('button').find(button => button.text() === 'Fusionner des domaines')!.trigger('click')
    expect(wrapper.get('[role="dialog"]').text()).toContain('Fusionner des domaines')
    await wrapper.findAll('button').find(button => button.text() === 'Annuler')!.trigger('click')
    expect(wrapper.find('[role="dialog"]').exists()).toBe(false)
    expect(fetch.mock.calls.some(([url]) => url === '/api/domains/merge')).toBe(false)
  })

  it('keeps merge errors visible in the dialog after confirmation', async () => {
    const fetch = mockFetch((url, init) => {
      if (url === '/api/domains/') return { body: [
        { id: '1', name: 'Finance', icon: 'mdi-bank', color: '#226B66', parentId: null, version: 1, children: [] },
        { id: '2', name: 'RH', icon: 'mdi-account', color: '#2F80ED', parentId: null, version: 1, children: [] },
      ] }
      if (url === '/api/domains/merge' && init?.method === 'POST')
        return { status: 409, body: { code: 'merge-name-conflict', detail: 'Conflit de noms.' } }
    })
    vi.stubGlobal('confirm', vi.fn(() => true))
    const wrapper = mountView()
    await flushPromises()
    await wrapper.findAll('button').find(button => button.text() === 'Fusionner des domaines')!.trigger('click')
    const selects = wrapper.findAllComponents({ name: 'VSelect' })
    selects.find(select => select.props('label') === 'Domaine source')!.vm.$emit('update:modelValue', '1')
    selects.find(select => select.props('label') === 'Domaine cible')!.vm.$emit('update:modelValue', '2')
    await flushPromises()
    await wrapper.findAll('button').find(button => button.text() === 'Aperçu puis fusion')!.trigger('click')
    await flushPromises()
    expect(fetch.mock.calls.some(([url]) => url === '/api/domains/merge')).toBe(true)
    expect(wrapper.get('[role="dialog"]').text()).toContain('merge-name-conflict')
  })

  it('shows domain paths and descriptions in the table', async () => {
    mockFetch(url => url === '/api/domains/' ? { body: [{
      id: '1', key: 'a', name: 'Finance', description: 'Comptes', icon: 'mdi-bank',
      color: '#226B66', parentId: null, version: 1, directObjectCount: 2,
      children: [{
        id: '2', key: 'b', name: 'Paie', description: 'Salaires', icon: 'mdi-cash',
        color: '#1E5E5A', parentId: '1', version: 1, directObjectCount: 1, children: [],
      }],
    }] } : undefined)
    const wrapper = mountView()
    await flushPromises()
    const rows = wrapper.findAll('tbody tr')
    expect(rows).toHaveLength(2)
    expect(rows[1]!.text()).toContain('Finance / Paie')
    expect(rows[1]!.text()).toContain('Salaires')
    expect(rows[0]!.get('.domain-color').attributes('style')).toContain('background-color: rgb(34, 107, 102)')
    expect(rows[1]!.get('.domain-color').attributes('style')).toContain('background-color: rgb(30, 94, 90)')
    expect(rows[1]!.text()).toContain('#1E5E5A')
    expect(wrapper.get('a[download]').attributes('href')).toBe('/api/domains/export')
  })

  it('reports an import conflict without claiming success', async () => {
    mockFetch((url, init) => {
      if (url === '/api/domains/') return { body: [] }
      if (url === '/api/domains/import' && init?.method === 'POST')
        return { status: 409, body: { code: 'domain-import-conflict', detail: 'Domaine différent.' } }
    })
    const wrapper = mountView()
    await flushPromises()
    const input = wrapper.get('input[type="file"]')
    if (!(input.element instanceof HTMLInputElement)) throw new Error('Champ fichier introuvable.')
    const click = vi.spyOn(input.element, 'click')
    await wrapper.findAll('button').find(button => button.text() === 'Importer JSON')!.trigger('click')
    expect(click).toHaveBeenCalledOnce()
    Object.defineProperty(input.element, 'files', {
      configurable: true, value: [{ size: 2, text: async () => '{}' }],
    })
    await input.trigger('change')
    await flushPromises()
    expect(wrapper.get('[role="alert"]').text()).toContain('domain-import-conflict')
    expect(wrapper.text()).not.toContain('domaine(s) importé(s)')
  })
})
