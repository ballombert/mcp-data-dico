import { apiWithMeta, json } from '../../api/client'
import type { AnnotationResponse, ColumnAnnotation, DescriptionAnnotation, ObjectAnnotation } from '../../api/types'

export type AnnotationType = 'source' | 'object' | 'column'
export type AnnotationKind = DescriptionAnnotation | ObjectAnnotation | ColumnAnnotation

const plural = (type: AnnotationType) => `${type}s`

export const annotationsApi = {
  get: <T extends AnnotationKind>(type: AnnotationType, id: number | string) =>
    apiWithMeta<AnnotationResponse<T>>(`/api/catalog/${plural(type)}/${encodeURIComponent(String(id))}/annotation`),
  put: <T extends AnnotationKind>(type: AnnotationType, id: number | string, annotation: T, etag: string) =>
    apiWithMeta<AnnotationResponse<T>>(
      `/api/catalog/${plural(type)}/${encodeURIComponent(String(id))}/annotation`,
      { ...json('PUT', annotation), headers: { 'If-Match': etag } },
    ),
}
