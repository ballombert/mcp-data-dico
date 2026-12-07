namespace DataDico.Shared.Contract;

public sealed record ValidationIssue(string Path, string Code, string Message);

public sealed class SnapshotValidator(SnapshotLimits limits)
{
    private const int MaxNameLength = 256;

    public IReadOnlyList<ValidationIssue> Validate(SnapshotDocument doc)
    {
        var issues = new List<ValidationIssue>();
        void Add(string path, string code, string message) => issues.Add(new(path, code, message));

        if (string.IsNullOrWhiteSpace(doc.FormatVersion))
            Add("formatVersion", "missing-field", "Version de format absente.");
        else if (!TryParseVersion(doc.FormatVersion, out var major) || major != 1)
            Add("formatVersion", "unsupported-format-version", $"Version de format '{doc.FormatVersion}' non prise en charge (1.x attendue).");

        if (doc.Kind != SnapshotDocument.TechnicalSnapshotKind)
            Add("kind", "unsupported-kind", $"Type de document '{doc.Kind}' non pris en charge.");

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
        }

        var scopeSchemas = new HashSet<string>(StringComparer.Ordinal);
        if (doc.Scope?.Schemas is not { Count: > 0 } schemas)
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
            if (scopeSchemas.Count > 0 && !scopeSchemas.Contains(o.Schema))
                Add($"{p}.schema", "object-outside-scope", $"Schema '{o.Schema}' hors perimetre.");
            if (!ObjectKinds.IsValid(o.Kind))
                Add($"{p}.kind", "invalid-value", "Type d'objet invalide (table ou view).");
            ValidateColumns(o, p, Add);
        }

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

    private void ValidateColumns(SnapshotObject o, string p, Action<string, string, string> add)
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
        }
    }

    private static bool TryParseVersion(string v, out int major)
    {
        major = 0;
        var parts = v.Split('.');
        return parts.Length == 2 && int.TryParse(parts[0], out major) && int.TryParse(parts[1], out _);
    }
}
