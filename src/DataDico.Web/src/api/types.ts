export interface Source {
  id: string
  key: string
  displayName: string
  description?: string | null
  engine: 'mysql' | 'sqlserver'
  host?: string | null
  port?: number | null
  database?: string | null
  username?: string | null
  secretRef?: string | null
  encrypt: boolean
  trustServerCertificate: boolean
  connectionStatus: 'configured' | 'not-configured'
  secretAvailable: boolean
  revision: number
  lastImportedAt?: string | null
  objectCount: number
}

export type SourceInput = Partial<Omit<Source, 'id' | 'key' | 'connectionStatus' | 'secretAvailable' | 'revision' | 'objectCount'>>

export interface ConnectionTest {
  ok: boolean
  category?: string | null
  message: string
  providerErrorCode?: number | null
  serverVersion?: string | null
  introspection: { canListSchemas: boolean; visibleSchemaCount: number }
}

export interface SchemaInfo {
  name: string
  completenessProven: boolean
}

export interface Operation {
  id: string
  kind: string
  sourceId: string
  sourceName: string
  state: 'pending' | 'running' | 'succeeded' | 'failed' | 'cancelled'
  step?: string | null
  counters: { objects: number; columns: number }
  startedAt: string
  endedAt?: string | null
  error?: { code: string; message: string; step?: string | null; providerErrorCode?: number | null } | null
  correlationId: string
  snapshotAvailable: boolean
  snapshotComplete?: boolean | null
  warnings: string[]
}

export interface DiffItem {
  change: string
  schema: string
  name: string
  kind: string
  details: string[]
}

export interface Preview {
  previewId: string | null
  status: 'ready' | 'source-resolution-required'
  document: { kind: string; sourceKey: string; sourceName: string; engine: string; schemas: string[]; complete: boolean; objectCount: number; extractedAt: string }
  target: { sourceId: string | null; displayName: string; match: string; revision: number } | null
  candidates: { id: string; displayName: string; database?: string | null }[]
  diff: { added: number; modified: number; retired: number; reactivated: number; unchanged: number; items: DiffItem[]; truncated: boolean } | null
  warnings: string[]
}

export interface ApplyResult {
  result: string
  sourceId: string
  revision: number
  counts: { added: number; modified: number; retired: number; reactivated: number; unchanged: number }
}

export interface SearchItem {
  id: number
  sourceId: string
  sourceName: string
  schema: string
  name: string
  qualifiedName: string
  kind: string
  status: string
  summary?: string | null
  columnCount: number
}

export interface SearchResponse {
  items: SearchItem[]
  total: number
  page: number
  pageSize: number
}

export interface CatalogObject {
  id: number
  sourceId: string
  sourceName: string
  schema: string
  name: string
  qualifiedName: string
  kind: string
  status: string
  retiredAt?: string | null
  comment?: string | null
  columns: {
    name: string
    ordinal: number
    nativeType: string
    isNullable: boolean
    defaultValue?: string | null
    isIdentity: boolean
    isComputed: boolean
    comment?: string | null
  }[]
  retiredColumns: { name: string; nativeType: string; retiredAt: string }[]
  primaryKey?: { name?: string | null; columns: string[] } | null
  uniqueConstraints: { name?: string | null; columns: string[] }[]
  foreignKeys: {
    name: string
    columns: string[]
    referencedSchema: string
    referencedObject: string
    referencedColumns: string[]
    onDelete?: string | null
    onUpdate?: string | null
    referencedObjectId?: number | null
  }[]
  referencedBy: { objectId: number; qualifiedName: string; foreignKey: string; columns: string[]; referencedColumns: string[] }[]
  indexes: { name: string; isUnique: boolean; isPrimaryKey: boolean; type?: string | null; filter?: string | null; columns: { name?: string | null; expression?: string | null; isDescending: boolean; isIncluded: boolean }[] }[]
}
