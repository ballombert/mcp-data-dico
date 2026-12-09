import { mount } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import ExportDictionaryButton from './ExportDictionaryButton.vue'

describe('ExportDictionaryButton', () => {
  afterEach(() => vi.restoreAllMocks())

  it('exports the selected source dictionary', async () => {
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {})
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response('{}', {
      headers: { 'content-disposition': 'attachment; filename="datadico-dict-crm.json"' },
    })))
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:test')
    vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => {})
    const wrapper = mount(ExportDictionaryButton, { props: { sourceId: 'source-1' } })

    await wrapper.get('button').trigger('click')
    await vi.waitFor(() => expect(click).toHaveBeenCalledOnce())
    expect(fetch).toHaveBeenCalledWith('/api/sources/source-1/dictionary', {
      headers: { 'X-DataDico-Request': '1' },
    })
  })
})
