import { flushPromises, mount, RouterLinkStub } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { CatalogObject } from '../../api/types'
import { mockFetch } from '../../test/fetchMock'
import ObjectView from './ObjectView.vue'

afterEach(() => vi.unstubAllGlobals())

const obj: CatalogObject = {
  id: 7, sourceId: 's', sourceName: 'Ventes', schema: 'sales', name: 'order_lines', qualifiedName: 'sales.order_lines',
  kind: 'table', status: 'active', comment: 'Lignes', nativeComment: 'Lignes',
  annotation: { descriptionStatus: 'undocumented', description: null, domain: null, isIgnored: false }, annotationVersion: 1,
  columns: [
    { id: 10, name: 'order_id', ordinal: 1, nativeType: 'int', isNullable: false, isIdentity: false, isComputed: false,
      annotation: { descriptionStatus: 'undocumented', description: null, isSensitive: false, enumValues: [] }, annotationVersion: 1 },
    { id: 11, name: 'line_no', ordinal: 2, nativeType: 'int', isNullable: false, isIdentity: false, isComputed: false,
      annotation: { descriptionStatus: 'undocumented', description: null, isSensitive: true, enumValues: [] }, annotationVersion: 1 },
  ],
  retiredColumns: [],
  primaryKey: { name: 'pk_lines', columns: ['order_id', 'line_no'] },
  uniqueConstraints: [],
  foreignKeys: [
    { name: 'fk_order', columns: ['order_id'], referencedSchema: 'sales', referencedObject: 'orders', referencedColumns: ['id'], referencedObjectId: 3 },
    { name: 'fk_ext', columns: ['line_no'], referencedSchema: 'other', referencedObject: 'x', referencedColumns: ['y'], referencedObjectId: null },
  ],
  referencedBy: [],
  businessRelations: [],
  indexes: [],
}

describe('ObjectView', () => {
  it('keeps composite key order and links FKs only to catalogued objects', async () => {
    mockFetch((url) => (url === '/api/catalog/objects/7' ? { body: obj } : undefined))
    const w = mount(ObjectView, { props: { id: '7' }, global: { stubs: { RouterLink: RouterLinkStub } } })
    await flushPromises()
    expect(w.text()).toContain('(order_id, line_no)')
    const links = w.findAllComponents(RouterLinkStub).map((l) => l.props('to'))
    expect(links).toContain('/catalog/objects/3')
    expect(w.text()).toContain('other.x (hors catalogue)')
  })

  it('reports an unknown object', async () => {
    mockFetch(() => ({ status: 404, body: { code: 'object-not-found', detail: 'Objet inconnu.' } }))
    const w = mount(ObjectView, { props: { id: '99' }, global: { stubs: { RouterLink: RouterLinkStub } } })
    await flushPromises()
    expect(w.find('.error').text()).toContain('object-not-found')
  })

  it('shows that a retired object keeps its documentation', async () => {
    mockFetch((url) => url === '/api/catalog/objects/7'
      ? { body: { ...obj, status: 'retired', retiredAt: '2026-12-08T00:00:00Z' } }
      : { body: { items: [], total: 0 } })
    const w = mount(ObjectView, { props: { id: '7' }, global: { stubs: { RouterLink: RouterLinkStub } } })
    await flushPromises()
    expect(w.find('[data-test="retired-banner"]').text()).toContain('documentation conservee')
  })
})
