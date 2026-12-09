namespace DataDico.Shared.Contract;

public sealed record ValidationIssue(string Path, string Code, string Message);

public sealed class SnapshotValidator(SnapshotLimits limits)
{
    private const int MaxNameLength = 300;

    public IReadOnlyList<ValidationIssue> Validate(SnapshotDocument doc)
    {
        var issues = new List<ValidationIssue>();
        void Add(string path, string code, string message) => issues.Add(new(path, code, message));

        if (string.IsNullOrWhiteSpace(doc.FormatVersion))
            Add("formatVersion", "missing-field", "Version de format absente.");
        else if (!TryParseVersion(doc.FormatVersion, out var major) || major != 1)
            Add("formatVersion", "unsupported-format-version", $"Version de format '{doc.FormatVersion}' non prise en charge (1.x attendue).");

        var enriched = doc.Kind == SnapshotDocument.EnrichedDictionaryKind;
        if (doc.Kind != SnapshotDocument.TechnicalSnapshotKind && !enriched)
            Add("kind", "unsupported-kind", $"Type de document '{doc.Kind}' non pris en charge.");
        if (enriched && (!TryParseVersion(doc.FormatVersion ?? "", out var enrichedMajor, out var enrichedMinor)
                         || enrichedMajor != 1 || enrichedMinor < 1))
            Add("kind", "unsupported-kind", "Le type enriched-dictionary exige le format 1.1 ou superieur.");
        if (doc.Kind == SnapshotDocument.TechnicalSnapshotKind &&
            (doc.ExportedAt is not null || doc.Relations is not null || doc.Source?.Annotation is not null ||
            doc.Objects?.Any(o => o is not null && (o.Status is not null || o.Annotation is not null ||
                                 o.Columns?.Any(c => c is not null && (c.Status is not null || c.Annotation is not null)) == true)) == true))
            Add("$", "status-not-allowed", "Les champs d'enrichissement sont interdits dans technical-snapshot.");

        if (doc.Source is null)
            Add("source", "missing-field", "Source absente.");
        else
        {
            if (string.IsNullOrWhiteSpace(doc.Source.Key) || doc.Source.Key.Length > 100)
                Add("source.key", "invalid-value", "Cle de source absente ou trop longue.");
            if (string.IsNullOrWhiteSpace(doc.Source.DisplayName) || doc.Source.DisplayName.Length > 100)
                Add("source.displayName", "invalid-value", "Libelle de source absent ou trop long.");
            if (!Engines.IsValid(doc.Source.Engine))
                Add("source.engine", "invalid-value", "Moteur non pris en charge.");
            if (enriched) ValidateAnnotation(doc.Source.Annotation, "source.annotation", false, Add);
        }

        var scopeSchemas = new HashSet<string>(StringComparer.Ordinal);
        if (doc.Scope?.Schemas is not { } schemas || (!enriched && schemas.Count == 0))
            Add("scope.schemas", "missing-field", "Perimetre absent.");
        else
            for (var i = 0; i < schemas.Count; i++)
                if (string.IsNullOrEmpty(schemas[i]) || !scopeSchemas.Add(schemas[i]))
                    Add($"scope.schemas[{i}]", "invalid-value", "Schema vide ou en double.");

        if (doc.Objects is null)
        {
            Add("objects", "missing-field", "Liste d'objets absente.");
            return issues;
        }
        if (doc.Objects.Count > limits.MaxObjects)
        {
            Add("objects", "too-many-objects", $"Plus de {limits.MaxObjects} objets.");
            return issues;
        }

        // Un element null rend la structure inexploitable : on s'arrete avant les controles qui la parcourent.
        var before = issues.Count;
        ReportNullItems(doc.Objects, Add);
        if (issues.Count > before) return issues;

        var objectKeys = new HashSet<(string, string)>();
        for (var i = 0; i < doc.Objects.Count; i++)
        {
            var o = doc.Objects[i];
            var p = $"objects[{i}]";
            if (string.IsNullOrEmpty(o.Schema) || string.IsNullOrEmpty(o.Name) || o.Name.Length > MaxNameLength || o.Schema.Length > MaxNameLength)
            {
                Add(p, "invalid-value", "Schema ou nom d'objet absent ou trop long.");
                continue;
            }
            if (!objectKeys.Add((o.Schema, o.Name)))
                Add(p, "duplicate-object", $"Objet en double : {o.Schema}.{o.Name}.");
            if (enriched && o.Status is not (null or "active" or "retired"))
                Add($"{p}.status", "invalid-value", "Statut d'objet invalide.");
            if (scopeSchemas.Count > 0 && !scopeSchemas.Contains(o.Schema))
                Add($"{p}.schema", "object-outside-scope", $"Schema '{o.Schema}' hors perimetre.");
            if (!ObjectKinds.IsValid(o.Kind))
                Add($"{p}.kind", "invalid-value", "Type d'objet invalide (table ou view).");
            if (enriched)
                ValidateAnnotation(o.Annotation, $"{p}.annotation", false, Add);
            ValidateColumns(o, p, Add, enriched);
        }

        if (enriched) ValidateRelations(doc, objectKeys, Add);

        for (var i = 0; i < doc.Objects.Count; i++)
        {
            var o = doc.Objects[i];
            foreach (var (fk, j) in (o.ForeignKeys ?? []).Select((fk, j) => (fk, j)))
            {
                if (fk.ReferencedSchema is null || fk.ReferencedObject is null) continue;
                if (scopeSchemas.Contains(fk.ReferencedSchema) && !objectKeys.Contains((fk.ReferencedSchema, fk.ReferencedObject)))
                    Add($"objects[{i}].foreignKeys[{j}]", "dangling-reference",
                        $"Objet reference absent du document : {fk.ReferencedSchema}.{fk.ReferencedObject}.");
            }
        }
        return issues;
    }

    private void ValidateColumns(SnapshotObject o, string p, Action<string, string, string> add, bool enriched)
    {
        if (o.Columns is not { Count: > 0 })
        {
            add($"{p}.columns", "missing-field", "Un objet doit avoir au moins une colonne.");
            return;
        }
        if (o.Columns.Count > limits.MaxColumnsPerObject)
        {
            add($"{p}.columns", "too-many-columns", $"Plus de {limits.MaxColumnsPerObject} colonnes.");
            return;
        }
        var names = new HashSet<string>(StringComparer.Ordinal);
        var ordinals = new HashSet<int>();
        for (var c = 0; c < o.Columns.Count; c++)
        {
            var col = o.Columns[c];
            var cp = $"{p}.columns[{c}]";
            if (string.IsNullOrEmpty(col.Name) || col.Name.Length > MaxNameLength)
            {
                add(cp, "invalid-value", "Nom de colonne absent ou trop long.");
                continue;
            }
            if (!names.Add(col.Name))
                add(cp, "duplicate-column", $"Colonne en double : {col.Name}.");
            if (col.Ordinal <= 0 || !ordinals.Add(col.Ordinal))
                add($"{cp}.ordinal", "invalid-value", "Position de colonne invalide ou en double.");
            if (string.IsNullOrEmpty(col.DataType) || string.IsNullOrEmpty(col.NativeType))
                add(cp, "missing-field", "Type de colonne absent.");
            if (enriched && col.Status is not (null or "active" or "retired"))
                add($"{cp}.status", "invalid-value", "Statut de colonne invalide.");
            if (enriched) ValidateAnnotation(col.Annotation, $"{cp}.annotation", true, add);
        }

        void CheckRefs(IEnumerable<string>? cols, string path)
        {
            if (cols is null || !cols.Any()) { add(path, "missing-field", "Liste de colonnes vide."); return; }
            foreach (var name in cols)
                if (!names.Contains(name))
                    add(path, "unknown-column-reference", $"Colonne inconnue : {name}.");
        }

        if (o.PrimaryKey is not null) CheckRefs(o.PrimaryKey.Columns, $"{p}.primaryKey");
        foreach (var (uk, j) in (o.UniqueConstraints ?? []).Select((x, j) => (x, j)))
            CheckRefs(uk.Columns, $"{p}.uniqueConstraints[{j}]");
        foreach (var (fk, j) in (o.ForeignKeys ?? []).Select((x, j) => (x, j)))
        {
            var fp = $"{p}.foreignKeys[{j}]";
            CheckRefs(fk.Columns, fp);
            if (string.IsNullOrEmpty(fk.ReferencedSchema) || string.IsNullOrEmpty(fk.ReferencedObject))
                add(fp, "missing-field", "Objet reference absent.");
            if (fk.ReferencedColumns is null || fk.Columns is null || fk.ReferencedColumns.Count != fk.Columns.Count)
                add(fp, "fk-column-count-mismatch", "Nombre de colonnes referencees different.");
        }
        foreach (var (ix, j) in (o.Indexes ?? []).Select((x, j) => (x, j)))
        {
            var ip = $"{p}.indexes[{j}]";
            if (ix.Columns is not { Count: > 0 }) { add(ip, "missing-field", "Index sans colonne."); continue; }
            foreach (var ic in ix.Columns)
            {
                if (ic.Name is not null && !names.Contains(ic.Name))
                    add(ip, "unknown-column-reference", $"Colonne inconnue : {ic.Name}.");
                if (ic.Name is null && string.IsNullOrEmpty(ic.Expression))
                    add(ip, "missing-field", "Element d'index sans colonne ni expression.");
            }
        }
    }

    private void ValidateRelations(SnapshotDocument doc, HashSet<(string, string)> objects,
        Action<string, string, string> add)
    {
        if (doc.Relations is null) { add("relations", "missing-field", "Liste de relations absente."); return; }
        if (doc.Relations.Count > limits.MaxRelations)
        {
            add("relations", "too-many-relations", $"Plus de {limits.MaxRelations} relations.");
            return;
        }
        var keys = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < doc.Relations.Count; i++)
        {
            var r = doc.Relations[i];
            var p = $"relations[{i}]";
            if (r is null) { add(p, "invalid-value", "Relation null."); continue; }
            if (string.IsNullOrWhiteSpace(r.Key) || !keys.Add(r.Key))
                add($"{p}.key", "duplicate-relation-key", "Cle de relation absente ou en double.");
            if (r.Status is not (null or "valid" or "orphaned"))
                add($"{p}.status", "invalid-value", "Statut de relation invalide.");
            if (string.IsNullOrWhiteSpace(r.Description) || r.Description.Length > 2000)
                add($"{p}.description", "invalid-value", "Description de relation absente ou trop longue.");
            if (r.Name?.Length > 100) add($"{p}.name", "invalid-value", "Nom de relation trop long.");
            var from = r.From is not null ? (r.From.Schema, r.From.Name) : (null, null);
            var to = r.To is not null ? (r.To.Schema, r.To.Name) : (null, null);
            var fromOk = from.Item1 is not null && from.Item2 is not null && objects.Contains((from.Item1, from.Item2));
            var toOk = to.Item1 is not null && to.Item2 is not null && objects.Contains((to.Item1, to.Item2));
            if (!fromOk || !toOk) add(p, "dangling-relation-reference", "Objet de relation absent du document.");
            if (r.ColumnPairs is not { Count: > 0 } pairs)
            {
                add($"{p}.columnPairs", "relation-pair-incomplete", "Au moins une paire est requise.");
                continue;
            }
            if (pairs.Count > limits.MaxRelationPairs)
                add($"{p}.columnPairs", "too-many-pairs", $"Plus de {limits.MaxRelationPairs} paires.");
            for (var j = 0; j < pairs.Count; j++)
            {
                var pair = pairs[j];
                if (pair is null)
                {
                    add($"{p}.columnPairs[{j}]", "invalid-value", "Paire null.");
                    continue;
                }
                if (string.IsNullOrEmpty(pair.From) || string.IsNullOrEmpty(pair.To))
                    add($"{p}.columnPairs[{j}]", "relation-pair-incomplete", "Paire incomplete.");
                if (fromOk && !ColumnExists(doc, from.Item1!, from.Item2!, pair.From))
                    add($"{p}.columnPairs[{j}].from", "relation-column-not-in-object", "Colonne absente de l'objet from.");
                if (toOk && !ColumnExists(doc, to.Item1!, to.Item2!, pair.To))
                    add($"{p}.columnPairs[{j}].to", "relation-column-not-in-object", "Colonne absente de l'objet to.");
            }
        }
    }

    private static bool ColumnExists(SnapshotDocument doc, string schema, string name, string? column) =>
        column is not null && doc.Objects!.FirstOrDefault(o => o.Schema == schema && o.Name == name)?
            .Columns?.Any(c => c.Name == column) == true;

    private void ValidateAnnotation(SourceAnnotation? a, string path, bool column,
        Action<string, string, string> add)
    {
        if (a is null) return;
        var trimmedDescription = a.Description?.Trim();
        if (a.DescriptionStatus is not ("undocumented" or "documented" or "cleared")
            || a.DescriptionStatus == "documented" &&
                (string.IsNullOrWhiteSpace(trimmedDescription) || trimmedDescription.Length > 4000)
            || a.DescriptionStatus != "documented" && a.Description is not null)
            add(path, "invalid-annotation", "Annotation de description invalide.");
        if (a is ObjectAnnotation obj && obj.Domain?.Trim().Length > 100)
            add($"{path}.domain", "invalid-annotation", "Domaine trop long.");
        if (a is ColumnAnnotation c)
        {
            if (c.EnumValues is null)
            {
                add($"{path}.enumValues", "invalid-annotation", "Liste d'enumerations absente.");
                return;
            }
            if (c.EnumValues.Count > limits.MaxEnumValues)
                add($"{path}.enumValues", "too-many-enum-values", $"Plus de {limits.MaxEnumValues} valeurs.");
            var values = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (value, i) in c.EnumValues.Select((x, i) => (x, i)))
            {
                if (value is null)
                {
                    add($"{path}.enumValues[{i}]", "invalid-value", "Enumeration null.");
                    continue;
                }
                if (string.IsNullOrEmpty(value.Value) || value.Value.Length > 200 ||
                    string.IsNullOrWhiteSpace(value.Label) || value.Label.Trim().Length > 500 || !values.Add(value.Value))
                    add($"{path}.enumValues[{i}]", "duplicate-enum-value", "Valeur d'enumeration invalide ou en double.");
            }
        }
    }

    private static void ReportNullItems(List<SnapshotObject> objects, Action<string, string, string> add)
    {
        static void Check<T>(IEnumerable<T?>? items, string path, Action<string, string, string> add)
        {
            var i = 0;
            foreach (var item in items ?? [])
            {
                if (item is null) add($"{path}[{i}]", "invalid-value", "Element null.");
                i++;
            }
        }

        Check(objects, "objects", add);
        for (var i = 0; i < objects.Count; i++)
        {
            var o = objects[i];
            if (o is null) continue;
            var p = $"objects[{i}]";
            Check(o.Columns, $"{p}.columns", add);
            Check(o.PrimaryKey?.Columns, $"{p}.primaryKey.columns", add);
            Check(o.UniqueConstraints, $"{p}.uniqueConstraints", add);
            foreach (var (uk, j) in (o.UniqueConstraints ?? []).Select((x, j) => (x, j)))
                Check(uk?.Columns, $"{p}.uniqueConstraints[{j}].columns", add);
            Check(o.ForeignKeys, $"{p}.foreignKeys", add);
            foreach (var (fk, j) in (o.ForeignKeys ?? []).Select((x, j) => (x, j)))
            {
                Check(fk?.Columns, $"{p}.foreignKeys[{j}].columns", add);
                Check(fk?.ReferencedColumns, $"{p}.foreignKeys[{j}].referencedColumns", add);
            }
            Check(o.Indexes, $"{p}.indexes", add);
            foreach (var (ix, j) in (o.Indexes ?? []).Select((x, j) => (x, j)))
                Check(ix?.Columns, $"{p}.indexes[{j}].columns", add);
            foreach (var (column, j) in (o.Columns ?? []).Select((x, j) => (x, j)))
                if (column?.Annotation is ColumnAnnotation columnAnnotation)
                    Check(columnAnnotation.EnumValues, $"{p}.columns[{j}].annotation.enumValues", add);
        }
    }

    private static bool TryParseVersion(string v, out int major, out int minor)
    {
        major = 0;
        minor = 0;
        var parts = v.Split('.');
        return parts.Length == 2 && int.TryParse(parts[0], out major) && int.TryParse(parts[1], out minor);
    }

    private static bool TryParseVersion(string v, out int major) => TryParseVersion(v, out major, out _);
}
