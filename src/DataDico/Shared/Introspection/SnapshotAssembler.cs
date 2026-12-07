using DataDico.Shared.Contract;

namespace DataDico.Shared.Introspection;

public sealed record ObjectRow(string Schema, string Name, string Kind, string? Comment);

public sealed record ColumnRow(string Schema, string Object, SnapshotColumn Column);

public sealed record KeyRow(string Schema, string Object, string Constraint, bool IsPrimary, string Column, int Position);

public sealed record ForeignKeyRow(string Schema, string Object, string Constraint, string Column, int Position,
    string ReferencedSchema, string ReferencedObject, string ReferencedColumn, string? OnDelete, string? OnUpdate);

public sealed record IndexRow(string Schema, string Object, string Index, bool IsUnique, bool IsPrimaryKey, string? Type,
    string? Filter, string? Column, string? Expression, int Position, bool IsDescending, bool IsIncluded);

public static class SnapshotAssembler
{
    public static List<SnapshotObject> Assemble(IEnumerable<ObjectRow> objects, IEnumerable<ColumnRow> columns,
        IEnumerable<KeyRow> keys, IEnumerable<ForeignKeyRow> foreignKeys, IEnumerable<IndexRow> indexes)
    {
        var map = new Dictionary<(string, string), SnapshotObject>();
        foreach (var o in objects)
            map[(o.Schema, o.Name)] = new SnapshotObject
            {
                Schema = o.Schema, Name = o.Name, Kind = o.Kind,
                Comment = string.IsNullOrEmpty(o.Comment) ? null : o.Comment,
                Columns = [], UniqueConstraints = [], ForeignKeys = [], Indexes = [],
            };

        foreach (var c in columns)
            if (map.TryGetValue((c.Schema, c.Object), out var o))
                o.Columns!.Add(c.Column);

        foreach (var g in keys.GroupBy(k => (k.Schema, k.Object, k.Constraint, k.IsPrimary)))
        {
            if (!map.TryGetValue((g.Key.Schema, g.Key.Object), out var o)) continue;
            var key = new SnapshotKey { Name = g.Key.Constraint, Columns = g.OrderBy(k => k.Position).Select(k => k.Column).ToList() };
            if (g.Key.IsPrimary) o.PrimaryKey = key;
            else o.UniqueConstraints!.Add(key);
        }

        foreach (var g in foreignKeys.GroupBy(f => (f.Schema, f.Object, f.Constraint)))
        {
            if (!map.TryGetValue((g.Key.Schema, g.Key.Object), out var o)) continue;
            var ordered = g.OrderBy(f => f.Position).ToList();
            var first = ordered[0];
            o.ForeignKeys!.Add(new SnapshotForeignKey
            {
                Name = g.Key.Constraint,
                Columns = ordered.Select(f => f.Column).ToList(),
                ReferencedSchema = first.ReferencedSchema,
                ReferencedObject = first.ReferencedObject,
                ReferencedColumns = ordered.Select(f => f.ReferencedColumn).ToList(),
                OnDelete = first.OnDelete,
                OnUpdate = first.OnUpdate,
            });
        }

        foreach (var g in indexes.GroupBy(i => (i.Schema, i.Object, i.Index)))
        {
            if (!map.TryGetValue((g.Key.Schema, g.Key.Object), out var o)) continue;
            var first = g.First();
            o.Indexes!.Add(new SnapshotIndex
            {
                Name = g.Key.Index, IsUnique = first.IsUnique, IsPrimaryKey = first.IsPrimaryKey,
                Type = first.Type, Filter = first.Filter,
                Columns = g.OrderBy(i => i.IsIncluded).ThenBy(i => i.Position).Select(i => new SnapshotIndexColumn
                {
                    Name = i.Column, Expression = i.Expression, IsDescending = i.IsDescending, IsIncluded = i.IsIncluded,
                }).ToList(),
            });
        }

        foreach (var o in map.Values)
        {
            o.Columns = o.Columns!.OrderBy(c => c.Ordinal).ToList();
            o.UniqueConstraints = o.UniqueConstraints!.OrderBy(k => k.Name, StringComparer.Ordinal).ToList();
            o.ForeignKeys = o.ForeignKeys!.OrderBy(k => k.Name, StringComparer.Ordinal).ToList();
            o.Indexes = o.Indexes!.OrderBy(k => k.Name, StringComparer.Ordinal).ToList();
        }

        return map.Values.OrderBy(o => o.Schema, StringComparer.Ordinal).ThenBy(o => o.Name, StringComparer.Ordinal).ToList();
    }
}
