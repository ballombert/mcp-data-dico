import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { defineComponent, ref } from 'vue'
import { createVuetify } from 'vuetify'
import EnumValuesEditor from './EnumValuesEditor.vue'

describe('EnumValuesEditor', () => {
  it('signals ordinal duplicates before submission and allows reordering', async () => {
    const values = ref([{ value: 'a', label: 'Un' }, { value: 'a', label: 'Deux' }])
    const Host = defineComponent({
      components: { EnumValuesEditor },
      setup: () => ({ values }),
      template: '<EnumValuesEditor v-model="values" />',
    })
    const wrapper = mount(Host, { global: { plugins: [createVuetify()] } })
    expect(wrapper.text()).toContain('Valeur dupliquée : a')
    await wrapper.findAll('button[aria-label="Monter"]')[1].trigger('click')
    expect(values.value[0].label).toBe('Deux')
  })
})
