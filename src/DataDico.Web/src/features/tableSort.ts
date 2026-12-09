import { ref } from 'vue'

export type SortValue = string | number | boolean | null | undefined
export type SortDirection = 'asc' | 'desc'

export function containsText(value: string | null | undefined, query: string): boolean {
  return (value ?? '').toUpperCase().includes(query.trim().toUpperCase())
}

export function useTableSort<K extends string>() {
  const field = ref<K>()
  const direction = ref<SortDirection>('asc')
  function toggle(key: K) {
    direction.value = field.value === key && direction.value === 'asc' ? 'desc' : 'asc'
    field.value = key
  }
  function reset() {
    field.value = undefined
    direction.value = 'asc'
  }
  function state(key: K) {
    return field.value === key ? direction.value === 'asc' ? 'ascending' : 'descending' : undefined
  }
  function symbol(key: K) {
    return field.value === key ? direction.value === 'asc' ? '↑' : '↓' : ''
  }
  return { field, direction, toggle, reset, state, symbol }
}

export function sortRows<T>(
  rows: T[],
  direction: SortDirection,
  value: (row: T) => SortValue,
  identity: (row: T) => string | number,
): T[] {
  return [...rows].sort((a, b) => {
    const av = value(a)
    const bv = value(b)
    if (av == null || bv == null) return av == null && bv == null ? compare(identity(a), identity(b)) : av == null ? 1 : -1
    const result = compare(av, bv)
    return result === 0 ? compare(identity(a), identity(b)) : direction === 'asc' ? result : -result
  })
}

function compare(a: string | number | boolean, b: string | number | boolean): number {
  const left = typeof a === 'string' ? a.toUpperCase() : a
  const right = typeof b === 'string' ? b.toUpperCase() : b
  return left < right ? -1 : left > right ? 1 : 0
}
