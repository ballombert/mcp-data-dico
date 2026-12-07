namespace DataDico.Shared.Contract;

/// <summary>Forme canonique apres validation : listes jamais nulles, commentaires vides = null.</summary>
public static class SnapshotNormalizer
{
    public static void Normalize(SnapshotDocument doc)
    {
        doc.Scope!.Warnings ??= [];
        foreach (var o in doc.Objects!)
        {
            o.Comment = Empty(o.Comment);
            o.UniqueConstraints ??= [];
            o.ForeignKeys ??= [];
            o.Indexes ??= [];
            foreach (var c in o.Columns!) c.Comment = Empty(c.Comment);
        }
    }

    private static string? Empty(string? s) => string.IsNullOrEmpty(s) ? null : s;
}
