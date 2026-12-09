import { describe, expect, it } from 'vitest'
import { containsText, sortRows } from './tableSort'

describe('table sort and text filters', () => {
  it('uses literal case-insensitive text matching without removing accents', () => {
    expect(containsText('ÉLÈVE_%', 'élève_%')).toBe(true)
    expect(containsText('eleve', 'élève')).toBe(false)
    expect(containsText('élèveXY', 'élève_%')).toBe(false)
  })

  it('sorts numerically and places absent values last in both directions', () => {
    const rows = [{ id: 1, n: null }, { id: 2, n: 10 }, { id: 3, n: 2 }]
    expect(sortRows(rows, 'asc', r => r.n, r => r.id).map(r => r.n)).toEqual([2, 10, null])
    expect(sortRows(rows, 'desc', r => r.n, r => r.id).map(r => r.n)).toEqual([10, 2, null])
  })
})
