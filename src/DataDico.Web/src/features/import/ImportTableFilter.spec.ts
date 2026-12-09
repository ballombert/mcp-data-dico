import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { nextTick } from 'vue'
import ImportTableFilter from './ImportTableFilter.vue'

describe('ImportTableFilter', () => {
  it('edits a draft, cancels with Escape and applies or clears explicitly', async () => {
    const wrapper = mount(ImportTableFilter, {
      attachTo: document.body,
      props: { label: 'Objet', modelValue: 'ancien' },
    })
    const trigger = wrapper.get('button[aria-label="Filtrer Objet : ancien"]')
    await trigger.trigger('click')
    expect(trigger.attributes('aria-expanded')).toBe('true')
    expect(document.activeElement).toBe(wrapper.get('input').element)
    await wrapper.get('input').setValue('nouveau')
    await wrapper.get('form').trigger('keydown', { key: 'Escape' })
    expect(wrapper.emitted('apply')).toBeUndefined()
    expect(document.activeElement).toBe(trigger.element)
    await trigger.trigger('click')
    expect((wrapper.get('input').element as HTMLInputElement).value).toBe('ancien')
    await wrapper.get('input').setValue('nouveau')
    await wrapper.get('form').trigger('submit')
    expect(wrapper.emitted('apply')).toEqual([['nouveau']])
    await trigger.trigger('click')
    await wrapper.findAll('form button').find(button => button.text() === 'Effacer')!.trigger('click')
    expect(wrapper.emitted('apply')).toEqual([['nouveau'], ['']])
    wrapper.unmount()
  })

  it('closes on an outside click without applying the draft', async () => {
    const wrapper = mount(ImportTableFilter, { attachTo: document.body, props: { label: 'Type', modelValue: '' } })
    await wrapper.get('button').trigger('click')
    await wrapper.get('input').setValue('table')
    document.body.click()
    await nextTick()
    expect(wrapper.emitted('apply')).toBeUndefined()
    expect(wrapper.get('button').attributes('aria-expanded')).toBe('false')
    wrapper.unmount()
  })
})
