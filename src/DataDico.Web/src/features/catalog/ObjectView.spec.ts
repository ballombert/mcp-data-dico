import { flushPromises, mount, RouterLinkStub } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { createVuetify } from 'vuetify'
import type { CatalogObject } from '../../api/types'
import { mockFetch } from '../../test/fetchMock'
import ObjectView from './ObjectView.vue'
import AnnotationEditor from './AnnotationEditor.vue'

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

function mountView(id: string) {
  vi.stubGlobal('ResizeObserver', class {
    observe() {}
    unobserve() {}
    disconnect() {}
  })
  return mount(ObjectView, {
    props: { id },
    global: {
      plugins: [createVuetify()],
      stubs: {
        RouterLink: RouterLinkStub,
        VDialog: { template: '<div class="v-dialog-test-stub"><slot /></div>' },
      },
    },
  })
}

describe('ObjectView', () => {
  it('keeps composite key order and links FKs only to catalogued objects', async () => {
    mockFetch((url) => (url === '/api/catalog/objects/7' ? { body: obj } : undefined))
    const w = mountView('7')
    await flushPromises()
    expect(w.text()).toContain('(order_id, line_no)')
    expect(w.text()).toContain('Description et domaine métier')
    expect(w.text()).toContain('Description métier')
    expect(w.text()).toContain('Aucune description métier')
    expect(w.text()).toContain('Domaine métier')
    expect(w.text()).toContain('Exclure des outils MCP')
    expect(w.text()).toContain('Annoter')
    await w.get('button[aria-label="Annoter la colonne order_id"]').trigger('click')
    await flushPromises()
    expect(w.text()).toContain('Annoter la colonne')
    const links = w.findAllComponents(RouterLinkStub).map((l) => l.props('to'))
    expect(links).toContain('/catalog/objects/3')
    expect(w.text()).toContain('other.x (hors catalogue)')
  })

  it('reports an unknown object', async () => {
    mockFetch(() => ({ status: 404, body: { code: 'object-not-found', detail: 'Objet inconnu.' } }))
    const w = mountView('99')
    await flushPromises()
    expect(w.find('.error').text()).toContain('object-not-found')
  })

  it('filters and sorts columns without changing the column action or technical order', async () => {
    mockFetch((url) => (url === '/api/catalog/objects/7' ? { body: obj } : undefined))
    const w = mountView('7')
    await flushPromises()
    await w.get('button[aria-label="Filtrer nom et sensibilite des colonnes"]').trigger('click')
    const sensitiveSelect = w.findAll('select').find(select => select.element.parentElement?.textContent?.includes('Sensible'))!
    await sensitiveSelect.setValue('true')
    expect(w.findAll('table.columns tbody tr')).toHaveLength(1)
    expect(w.find('table.columns tbody').text()).toContain('line_no')
    await w.findAll('button').find(button => button.text() === 'Reinitialiser les filtres des colonnes')!.trigger('click')
    const nameSort = w.findAll('table.columns th button').find(button => button.text().includes('Nom'))!
    await nameSort.trigger('click')
    expect(w.findAll('table.columns tbody tr')[0]!.text()).toContain('line_no')
    await w.get('button[aria-label="Annoter la colonne line_no"]').trigger('click')
    await flushPromises()
    expect(w.text()).toContain('line_no')
    await w.findAll('button').find(button => button.text() === 'Reinitialiser le tri des colonnes')!.trigger('click')
    expect(w.findAll('table.columns tbody tr')[0]!.text()).toContain('order_id')
  })

  it('filters indexes by uniqueness and name', async () => {
    mockFetch((url) => url === '/api/catalog/objects/7' ? { body: {
      ...obj,
      indexes: [
        { name: 'IX_ORDER', isUnique: false, isPrimaryKey: false, columns: [] },
        { name: 'PK_LINES', isUnique: true, isPrimaryKey: true, columns: [] },
      ],
    } } : undefined)
    const w = mountView('7')
    await flushPromises()
    await w.get('button[aria-label="Filtrer unicite"]').trigger('click')
    const unique = w.findAll('select').find(select => select.element.parentElement?.textContent?.includes('Unicite'))!
    await unique.setValue('true')
    expect(w.text()).toContain('PK_LINES')
    expect(w.text()).not.toContain('IX_ORDER')
  })

  it('paginates columns and indexes independently after filtering and sorting', async () => {
    const large = {
      ...obj,
      columns: Array.from({ length: 32 }, (_, i) => ({ ...obj.columns[0]!, id: i + 100, ordinal: i + 1, name: `col_${String(i).padStart(2, '0')}` })),
      indexes: Array.from({ length: 30 }, (_, i) => ({ name: `idx_${String(i).padStart(2, '0')}`, isUnique: i < 28, isPrimaryKey: false, columns: [] })),
    }
    mockFetch((url) => (url === '/api/catalog/objects/7' ? { body: large } : undefined))
    const w = mountView('7')
    await flushPromises()
    await w.get('nav[aria-label="Pagination des colonnes"] button:last-child').trigger('click')
    await w.get('nav[aria-label="Pagination des index"] button:last-child').trigger('click')
    expect(w.find('table.columns tbody tr').text()).toContain('col_25')
    await w.get('button[aria-label="Filtrer unicite"]').trigger('click')
    await w.findAll('select').find(s => s.element.parentElement?.textContent?.includes('Unicite'))!.setValue('true')
    expect(w.get('nav[aria-label="Pagination des index"]').text()).toContain('Page 1 / 2')
    expect(w.get('nav[aria-label="Pagination des colonnes"]').text()).toContain('Page 2 / 2')
    const nameSort = w.findAll('table.columns th button').find(b => b.text().includes('Nom'))!
    await nameSort.trigger('click')
    await nameSort.trigger('click')
    expect(w.get('nav[aria-label="Pagination des colonnes"]').text()).toContain('Page 1 / 2')
    expect(w.find('table.columns tbody tr').text()).toContain('col_31')
    expect(w.find('button[aria-label="Annoter la colonne col_31"]').exists()).toBe(true)
    await w.get('button[aria-label="Filtrer type de colonne"]').trigger('click')
    await w.get('table.columns input').setValue('inexistant')
    expect(w.text()).toContain('Aucune colonne ne correspond.')
    expect(w.find('table.columns').exists()).toBe(true)
  })

  it('clamps pages after reloading smaller data', async () => {
    let columns = Array.from({ length: 60 }, (_, i) => ({ ...obj.columns[0]!, id: i + 100, ordinal: i + 1, name: `col_${i}` }))
    mockFetch((url) => (url === '/api/catalog/objects/7' ? { body: { ...obj, columns } } : undefined))
    const w = mountView('7')
    await flushPromises()
    const next = w.get('nav[aria-label="Pagination des colonnes"] button:last-child')
    await next.trigger('click')
    await next.trigger('click')
    expect(w.get('nav[aria-label="Pagination des colonnes"]').text()).toContain('Page 3 / 3')
    columns = columns.slice(0, 27)
    w.findComponent(AnnotationEditor).vm.$emit('saved')
    await flushPromises()
    expect(w.get('nav[aria-label="Pagination des colonnes"]').text()).toContain('Page 2 / 2')
    expect(w.findAll('table.columns tbody tr')).toHaveLength(2)
  })

  it('shows that a retired object keeps its documentation', async () => {
    mockFetch((url) => url === '/api/catalog/objects/7'
      ? { body: { ...obj, status: 'retired', retiredAt: '2026-12-08T00:00:00Z' } }
      : { body: { items: [], total: 0 } })
    const w = mountView('7')
    await flushPromises()
    expect(w.find('[data-test="retired-banner"]').text()).toContain('documentation conservee')
  })
})
