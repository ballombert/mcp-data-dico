import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import type { Preview } from '../../api/types'
import RetirementSummary from './RetirementSummary.vue'

describe('RetirementSummary', () => {
  it('shows annotated retirements and relation revalidation', () => {
    const preview: Preview = {
      previewId: 'p', status: 'ready',
      document: { kind: 'technical-snapshot', sourceKey: 's', sourceName: 'Source', engine: 'mysql',
        schemas: ['sales'], complete: true, objectCount: 2, extractedAt: '2026-12-08T00:00:00Z' },
      target: { sourceId: 's', displayName: 'Source', match: 'same-key', revision: 1 },
      candidates: [], annotations: { added: 0, unchanged: 0, conflicts: 0, targetMissing: 0, items: [], truncated: false },
      warnings: [], previewVersion: 1,
      diff: {
        retired: 1, reactivated: 1, added: 0, modified: 0, unchanged: 0, truncated: false,
        items: [
          { change: 'retired', schema: 'sales', name: 'old_orders', kind: 'table', details: [], annotated: true,
            changes: [], relationCount: 1 },
          { change: 'reactivated', schema: 'sales', name: 'orders', kind: 'table', details: [], annotated: true,
            changes: [], relationCount: 1 },
        ],
      },
      relations: {
        added: 0, unchanged: 0, conflicts: 0, orphaned: 0, items: [], truncated: false,
        impacted: [{ id: 'r', key: 'r', name: 'commande-client', before: 'orphaned', after: 'valid', reasons: [] }],
      },
      retirement: { applied: true, reason: null, absentNotRetired: 0, warnings: [] },
    }
    const wrapper = mount(RetirementSummary, { props: { preview } })
    expect(wrapper.text()).toContain('old_orders sera retire')
    expect(wrapper.text()).toContain('orders sera reactive')
    expect(wrapper.findAll('.badge')).toHaveLength(2)
    expect(wrapper.text()).toContain('sera revalidee')
  })

  it.each([
    ['incomplete-snapshot', 'Aucun retrait : instantane incomplet', 2],
    ['enriched-dictionary', 'Aucun retrait : dictionnaire enrichi', 3],
  ])('shows why %s applies no retirement', (reason, title, count) => {
    const preview = basePreview()
    preview.retirement = {
      applied: false, reason, absentNotRetired: count,
      warnings: reason === 'incomplete-snapshot' ? ['completeness-not-proven:crm'] : [],
    }
    preview.diff!.retired = 0
    preview.diff!.reactivated = 0
    preview.diff!.items = []
    const wrapper = mount(RetirementSummary, { props: { preview } })
    expect(wrapper.text()).toContain(title)
    expect(wrapper.text()).toContain(`${count} objet(s) absent(s) ne seront pas retires`)
    expect(wrapper.text()).toContain(preview.retirement.warnings[0] ?? '')
  })

  it('warns explicitly when a complete snapshot empties a schema', () => {
    const preview = basePreview()
    preview.retirement.warnings = ['schema-emptied:crm']
    const wrapper = mount(RetirementSummary, { props: { preview } })
    expect(wrapper.get('[data-test="schema-emptied"]').text())
      .toContain('schema crm du perimetre est vide')
  })
})

function basePreview(): Preview {
  return {
    previewId: 'p', status: 'ready',
    document: { kind: 'technical-snapshot', sourceKey: 's', sourceName: 'Source', engine: 'mysql',
      schemas: ['sales'], complete: true, objectCount: 2, extractedAt: '2026-12-08T00:00:00Z' },
    target: { sourceId: 's', displayName: 'Source', match: 'same-key', revision: 1 },
    candidates: [], annotations: { added: 0, unchanged: 0, conflicts: 0, targetMissing: 0, items: [], truncated: false },
    warnings: [], previewVersion: 1,
    diff: { retired: 1, reactivated: 0, added: 0, modified: 0, unchanged: 0, truncated: false, items: [] },
    relations: { added: 0, unchanged: 0, conflicts: 0, orphaned: 0, items: [], truncated: false, impacted: [] },
    retirement: { applied: true, reason: null, absentNotRetired: 0, warnings: [] },
  }
}
