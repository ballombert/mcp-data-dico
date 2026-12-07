using DataDico.Shared.Contract;

namespace DataDico.Tests.Infrastructure;

public static class TestData
{
    public static SnapshotDocument Snapshot(string key, params string[] schemas) => Document(key, schemas,
        schemas.SelectMany(s => new[] { Customer(s), Orders(s) }).ToList());

    public static SnapshotDocument Document(string key, IEnumerable<string> schemas, List<SnapshotObject> objects,
        bool complete = true, string engine = "mysql", string name = "CRM") => new()
    {
        FormatVersion = "1.0",
        Kind = "technical-snapshot",
        Generator = new GeneratorInfo { Name = "datadico", Version = "0.1.0" },
        ExtractedAt = new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero),
        Source = new SnapshotSource { Key = key, DisplayName = name, Engine = engine, Database = "crm", ServerVersion = "8.4.0" },
        Scope = new SnapshotScope { Schemas = schemas.ToList(), Complete = complete, Warnings = [] },
        Objects = objects,
    };

    public static SnapshotColumn Col(string name, int ordinal, string type = "int", bool nullable = false, string? comment = null) => new()
    {
        Name = name, Ordinal = ordinal, DataType = type, NativeType = type, IsNullable = nullable, Comment = comment,
    };

    public static SnapshotObject Table(string schema, string name, params SnapshotColumn[] columns) => new()
    {
        Schema = schema, Name = name, Kind = "table", Columns = columns.ToList(),
        PrimaryKey = new SnapshotKey { Name = "PRIMARY", Columns = [columns[0].Name!] },
        UniqueConstraints = [], ForeignKeys = [],
        Indexes = [new SnapshotIndex { Name = "PRIMARY", IsUnique = true, IsPrimaryKey = true, Type = "btree",
            Columns = [new SnapshotIndexColumn { Name = columns[0].Name }] }],
    };

    public static SnapshotObject Customer(string schema)
    {
        var t = Table(schema, "customer", Col("id", 1), Col("email", 2, "varchar", comment: "Adresse de contact"), Col("name", 3, "varchar", true));
        t.Comment = "Clients";
        return t;
    }

    public static SnapshotObject Orders(string schema)
    {
        var t = Table(schema, "orders", Col("id", 1), Col("customer_id", 2), Col("order_date", 3, "datetime"));
        t.ForeignKeys = [new SnapshotForeignKey { Name = "fk_orders_customer", Columns = ["customer_id"], ReferencedSchema = schema,
            ReferencedObject = "customer", ReferencedColumns = ["id"], OnDelete = "NO ACTION", OnUpdate = "NO ACTION" }];
        t.Indexes!.Add(new SnapshotIndex { Name = "ix_orders_date", Type = "btree",
            Columns = [new SnapshotIndexColumn { Name = "order_date", IsDescending = true }] });
        return t;
    }

    public static SnapshotDocument Clone(SnapshotDocument doc) =>
        System.Text.Json.JsonSerializer.Deserialize<SnapshotDocument>(
            System.Text.Json.JsonSerializer.Serialize(doc, SnapshotJson.Options), SnapshotJson.Options)!;
}
