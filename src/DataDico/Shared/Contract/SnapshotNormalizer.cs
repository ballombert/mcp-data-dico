namespace DataDico.Shared.Contract;

/// <summary>Forme canonique apres validation : listes jamais nulles, commentaires vides = null.</summary>
public static class SnapshotNormalizer
{
    public static void Normalize(SnapshotDocument doc)
    {
        doc.Scope!.Warnings ??= [];
        NormalizeAnnotation(doc.Source!.Annotation);
        foreach (var o in doc.Objects!)
        {
            o.Comment = Empty(o.Comment);
            NormalizeAnnotation(o.Annotation);
            o.UniqueConstraints ??= [];
            o.ForeignKeys ??= [];
            o.Indexes ??= [];
            foreach (var c in o.Columns!)
            {
                c.Comment = Empty(c.Comment);
                NormalizeAnnotation(c.Annotation);
            }
        }
    }

    private static string? Empty(string? s) => string.IsNullOrEmpty(s) ? null : s;

    private static void NormalizeAnnotation(SourceAnnotation? annotation)
    {
        if (annotation is null) return;
        annotation.Description = annotation.Description?.Trim();
        if (annotation is ObjectAnnotation o) o.Domain = string.IsNullOrWhiteSpace(o.Domain) ? null : o.Domain.Trim();
        if (annotation is ColumnAnnotation c)
            foreach (var value in c.EnumValues)
                value.Label = value.Label?.Trim();
    }
}
