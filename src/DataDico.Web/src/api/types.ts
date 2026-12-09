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
  descriptionStatus: 'undocumented' | 'documented' | 'cleared'
  annotationVersion: number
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
  objectId?: number | null
  from?: { schema: string; name: string } | null
  schema: string
  name: string
  kind: string
  details: string[]
  annotated: boolean
  changes: DriftChange[]
  relationCount: number
  relationsImpacted?: number
  columns?: { kept: number; added: number; retired: number } | null
}

export interface DriftChange {
  code: string
  column?: string | null
  before?: string | null
  after?: string | null
  annotated: boolean
  truncated: boolean
}

export interface DriftChangeRow {
  schema: string
  name: string
  kind: string
  change: string
  column?: string | null
  before?: string | null
  after?: string | null
  annotated: boolean
  truncated: boolean
}

export interface DriftRowsPage {
  items: DriftChangeRow[]
  total: number
  page: number
  pageSize: number
  previewVersion: number
}

export interface ChangesPage {
  items: DiffItem[]
  total: number
  page: number
  pageSize: number
  previewVersion: number
}

export interface Preview {
  previewId: string | null
  status: 'ready' | 'source-resolution-required'
  document: { kind: string; sourceKey: string; sourceName: string; engine: string; schemas: string[]; complete: boolean; objectCount: number; extractedAt: string }
  target: { sourceId: string | null; displayName: string; match: string; revision: number } | null
  candidates: { id: string; displayName: string; database?: string | null }[]
  diff: { added: number; modified: number; retired: number; reactivated: number; unchanged: number; renamed?: number; items: DiffItem[]; truncated: boolean;
    renameCandidates?: { from: RenameCandidate[]; to: RenameCandidate[] } } | null
  annotations: { added: number; unchanged: number; conflicts: number; targetMissing: number; items: unknown[]; truncated: boolean }
  relations: { added: number; unchanged: number; conflicts: number; orphaned: number; items: unknown[]; impacted: RelationImpact[]; truncated: boolean }
  retirement: { applied: boolean; reason: string | null; absentNotRetired: number; warnings: string[] }
  warnings: string[]
  previewVersion: number
}

export interface ApplyResult {
  result: string
  sourceId: string
  revision: number
  counts: { added: number; modified: number; retired: number; reactivated: number; unchanged: number; renamed: number; relationsOrphaned: number; relationsRevalidated: number; annotationsReplaced: number; annotationsKept: number }
}

export interface RenameCandidate { objectId?: number | null; schema: string; name: string; kind: string }

export interface RelationImpact {
  id: string
  key: string
  name?: string | null
  before: 'valid' | 'orphaned'
  after: 'valid' | 'orphaned'
  reasons: string[]
}

export interface ConflictItem {
  id: string
  target: { type: 'source' | 'object' | 'column' | 'relation'; schema?: string; object?: string; column?: string; relationKey?: string }
  local: Record<string, unknown>
  incoming: Record<string, unknown>
  differences: string[]
  choice: 'keep-local' | 'replace'
}

export interface ConflictPage {
  items: ConflictItem[]
  total: number
  page: number
  pageSize: number
  previewVersion: number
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
  descriptionStatus: 'undocumented' | 'documented' | 'cleared'
  domain?: string | null
  isIgnored: boolean
  summarySource: 'annotation' | 'native'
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
  nativeComment?: string | null
  annotation: ObjectAnnotation
  annotationVersion: number
  columns: {
    id: number
    name: string
    ordinal: number
    nativeType: string
    isNullable: boolean
    defaultValue?: string | null
    isIdentity: boolean
    isComputed: boolean
    comment?: string | null
    annotation: ColumnAnnotation
    annotationVersion: number
  }[]
  retiredColumns: { id: number; name: string; nativeType: string; retiredAt: string; annotation: ColumnAnnotation; annotationVersion: number }[]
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
  businessRelations: BusinessRelation[]
  indexes: { name: string; isUnique: boolean; isPrimaryKey: boolean; type?: string | null; filter?: string | null; columns: { name?: string | null; expression?: string | null; isDescending: boolean; isIncluded: boolean }[] }[]
}

export interface BusinessRelation {
  id: string
  key: string
  type: 'business'
  status: 'valid' | 'orphaned'
  orphanReasons: string[]
  name?: string | null
  description: string
  from: { objectId: number; qualifiedName: string }
  to: { objectId: number; qualifiedName: string }
  columnPairs: {
    ordinal: number
    from: { columnId: number; name: string }
    to: { columnId: number; name: string }
  }[]
  version: number
  createdAt: string
  updatedAt: string
  direction?: 'incoming' | 'outgoing'
}

export interface RelationInput {
  fromObjectId: number
  toObjectId: number
  name?: string | null
  description: string
  columnPairs: { fromColumnId: number; toColumnId: number }[]
}

export interface DescriptionAnnotation {
  descriptionStatus: 'undocumented' | 'documented' | 'cleared'
  description?: string | null
}

export interface ObjectAnnotation extends DescriptionAnnotation {
  domain?: string | null
  isIgnored: boolean
}

export interface ColumnAnnotation extends DescriptionAnnotation {
  isSensitive: boolean
  enumValues: { value: string; label: string }[]
}

export interface AnnotationResponse<T = unknown> {
  target: { type: 'source' | 'object' | 'column'; id: number | string; qualifiedName: string }
  annotation: T
  nativeComment?: string | null
  annotationVersion: number
  annotatedAt?: string | null
}
