import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import type { Preview } from '../../api/types'
import { mockFetch } from '../../test/fetchMock'
import RenameMappingPanel from './RenameMappingPanel.vue'

describe('RenameMappingPanel', () => {
  it('submits only explicit mappings and replaces the preview', async () => {
    const preview: Preview = {
      previewId: 'p', previewVersion: 1, status: 'ready',
      document: { kind: 'technical-snapshot', sourceKey: 's', sourceName: 'Source', engine: 'mysql',
        schemas: ['sales'], complete: true, objectCount: 2, extractedAt: '2026-12-08' },
      target: { sourceId: 's', displayName: 'Source', match: 'same-key', revision: 1 }, candidates: [], warnings: [],
      annotations: { added: 0, unchanged: 0, conflicts: 0, targetMissing: 0, items: [], truncated: false },
      relations: { added: 0, unchanged: 0, conflicts: 0, orphaned: 0, items: [], impacted: [], truncated: false },
      retirement: { applied: true, reason: null, absentNotRetired: 0, warnings: [] },
      diff: {
        added: 1, modified: 0, retired: 1, reactivated: 0, unchanged: 0, renamed: 0, items: [], truncated: false,
        renameCandidates: {
          from: [{ objectId: 42, schema: 'sales', name: 'customer', kind: 'table' }],
          to: [{ objectId: null, schema: 'sales', name: 'customer_v2', kind: 'table' }],
        },
      },
    }
    const mapped = { ...preview, previewVersion: 2 }
    const fetch = mockFetch(() => ({ body: mapped }))
    const wrapper = mount(RenameMappingPanel, { props: { preview } })
    await wrapper.get('select').setValue('42')
    await wrapper.get('[data-test="verify-renames"]').trigger('click')
    await flushPromises()

    const request = fetch.mock.calls[0][1]!
    expect(JSON.parse(request.body as string)).toEqual({
      items: [{ fromObjectId: 42, to: { schema: 'sales', name: 'customer_v2' } }],
    })
    expect(wrapper.emitted('mapped')?.[0]).toEqual([mapped])
  })
})
