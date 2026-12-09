using DataDico.IntegrationTests.Fixtures;
using DataDico.Shared.Catalog;
using DataDico.Shared.Introspection;
using DataDico.Shared.Introspection.SqlServer;
using DataDico.Shared.Sync;

namespace DataDico.IntegrationTests;

[Collection("sqlserver")]
public class SqlServerIntrospectorTests(SqlServerFixture db)
{
    private readonly SqlServerIntrospector _sut = new();
    private static readonly string[] Scope = ["hr", "sales"];

    [SqlServerFact]
    public async Task Test_reports_version_and_visible_schemas()
    {
        var result = await _sut.TestAsync(db.Settings(), default);
        Assert.StartsWith("16.", result.ServerVersion);
        var schemas = await _sut.ListSchemasAsync(db.Settings(), default);
        Assert.True(Assert.Single(schemas, s => s.Name == "sales").CompletenessProven);
        Assert.True(Assert.Single(schemas, s => s.Name == "hr").CompletenessProven);
    }

    [SqlServerFact]
    public async Task Extracts_expected_metadata()
    {
        var result = await _sut.ExtractAsync(db.Settings(), Scope, new NullProgress(), default);
        Assert.True(result.Complete, string.Join(",", result.Warnings));
        var objects = result.Objects;
        Assert.Equal(6, objects.Count);

        var customer = objects.Object("sales", "customer");
        Assert.Equal("Clients", customer.Comment);
        Assert.Equal(["id", "email", "name", "score", "created_at", "notes", "email_upper"], customer.Columns!.Select(c => c.Name!));
        Assert.True(customer.Column("id").IsIdentity);
        Assert.Equal("Adresse de contact", customer.Column("email").Comment);
        Assert.Equal("sales.email_address", customer.Column("email").NativeType);
        Assert.Equal("nvarchar(100)", customer.Column("name").NativeType);
        Assert.Equal(100, customer.Column("name").MaxLength);
        Assert.Contains("n/a", customer.Column("name").DefaultValue!);
        Assert.Equal("nvarchar(max)", customer.Column("notes").NativeType);
        Assert.Equal("decimal(10,2)", customer.Column("score").NativeType);
        Assert.Equal("datetime2(3)", customer.Column("created_at").NativeType);
        Assert.True(customer.Column("email_upper").IsComputed);
        Assert.Contains("upper", customer.Column("email_upper").ComputedExpression!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(["id"], customer.PrimaryKey!.Columns!);
        Assert.Equal("pk_customer", customer.PrimaryKey.Name);
        Assert.Contains(customer.UniqueConstraints!, u => u.Name == "uq_customer_email");

        var orders = objects.Object("sales", "orders");
        var fk = Assert.Single(orders.ForeignKeys!);
        Assert.Equal(("fk_orders_customer", "sales", "customer", "CASCADE"), (fk.Name, fk.ReferencedSchema, fk.ReferencedObject, fk.OnDelete));
        var desc = Assert.Single(orders.Indexes!, i => i.Name == "ix_orders_date");
        Assert.True(desc.Columns!.Single(c => c.Name == "order_date").IsDescending);
        Assert.True(desc.Columns!.Single(c => c.Name == "status").IsIncluded);
        var filtered = Assert.Single(orders.Indexes!, i => i.Name == "ix_orders_open");
        Assert.Contains("open", filtered.Filter!);

        Assert.Equal("view", objects.Object("sales", "v_customer").Kind);
        Assert.Equal("table", objects.Object("hr", "customer").Kind);

        var doc = ExtractionAssertions.Document("sqlserver", SqlServerFixture.Database, result.ServerVersion, result, Scope);
        ExtractionAssertions.AssertExportable(doc, SqlServerFixture.ReaderPassword, "dd_reader");
    }

    [SqlServerFact]
    public async Task Preserves_quoted_names_and_homonyms()
    {
        var result = await _sut.ExtractAsync(db.Settings(), Scope, new NullProgress(), default);

        var quoted = result.Objects.Object("sales", "Order Line");
        Assert.Equal("table", quoted.Kind);
        Assert.Equal(["select", "child_first", "child_second"], quoted.Columns!.Select(c => c.Name));
        Assert.Equal(["id", "label"], result.Objects.Object("hr", "customer").Columns!.Select(c => c.Name));
        Assert.Equal(["id", "email", "name", "score", "created_at", "notes", "email_upper"],
            result.Objects.Object("sales", "customer").Columns!.Select(c => c.Name));
    }

    [SqlServerFact]
    public async Task Preserves_composite_fk_order()
    {
        var result = await _sut.ExtractAsync(db.Settings(), Scope, new NullProgress(), default);

        var parent = result.Objects.Object("sales", "composite_parent");
        Assert.Equal(["parent_first", "parent_second"], parent.Columns!.Select(c => c.Name));
        Assert.Equal(["parent_second", "parent_first"], parent.PrimaryKey!.Columns);
        var child = result.Objects.Object("sales", "Order Line");
        Assert.Equal(["select", "child_first", "child_second"], child.Columns!.Select(c => c.Name));
        var fk = Assert.Single(child.ForeignKeys!);
        Assert.Equal(("fk_order_line_composite", "sales", "composite_parent"), (fk.Name, fk.ReferencedSchema, fk.ReferencedObject));
        Assert.Equal(["child_second", "child_first"], fk.Columns);
        Assert.Equal(["parent_second", "parent_first"], fk.ReferencedColumns);
    }

    [SqlServerFact]
    public async Task Extraction_uses_only_catalog_queries()
    {
        // dd_reader n'a que VIEW DEFINITION : toute lecture de table echouerait.
        var result = await _sut.ExtractAsync(db.Settings(), Scope, new NullProgress(), default);
        Assert.Equal(6, result.Objects.Count);
    }

    [SqlServerFact]
    public async Task Limited_user_cannot_extract_invisible_schema()
    {
        var ex = await Assert.ThrowsAsync<SourceException>(() =>
            _sut.ExtractAsync(db.Settings("dd_limited"), ["hr"], new NullProgress(), default));
        Assert.Equal(SourceErrorCategories.SchemaInaccessible, ex.Category);
    }

    [SqlServerFact]
    public async Task Limited_user_partial_grant_marks_snapshot_incomplete()
    {
        var result = await _sut.ExtractAsync(db.Settings("dd_limited"), ["sales"], new NullProgress(), default);
        Assert.False(result.Complete);
        Assert.Contains("completeness-not-proven:sales", result.Warnings);
        Assert.Equal("customer", Assert.Single(result.Objects).Name);
        var document = ExtractionAssertions.Document("sqlserver", SqlServerFixture.Database, result.ServerVersion, result, ["sales"]);
        var preview = ImportPlanner.Build(document, null,
            [new CatalogObject { Schema = "sales", Name = "orders", Status = CatalogStatus.Active }], []).Diff;
        Assert.False(preview.Retirement.Applied);
        Assert.Equal(1, preview.Retirement.Conflicts);
        Assert.DoesNotContain(preview.Items, item => item.Change == ChangeKinds.Retired);
    }

    [SqlServerFact]
    public async Task Wrong_password_is_authentication_failed()
    {
        var ex = await Assert.ThrowsAsync<SourceException>(() => _sut.TestAsync(db.Settings(password: "wrong-Sentinel-pwd"), default));
        Assert.Equal(SourceErrorCategories.AuthenticationFailed, ex.Category);
        Assert.DoesNotContain("wrong-Sentinel-pwd", ex.ToString());
    }

    [SqlServerFact]
    public async Task Unknown_host_is_unreachable()
    {
        var settings = db.Settings() with { Host = "127.0.0.1", Port = 1, ConnectTimeout = TimeSpan.FromSeconds(3) };
        var ex = await Assert.ThrowsAsync<SourceException>(() => _sut.TestAsync(settings, default));
        Assert.Equal(SourceErrorCategories.Unreachable, ex.Category);
    }

    [SqlServerFact]
    public async Task Unknown_database_is_reported()
    {
        var ex = await Assert.ThrowsAsync<SourceException>(() => _sut.TestAsync(db.Settings(database: "DdMissing"), default));
        Assert.Contains(ex.Category, new[] { SourceErrorCategories.DatabaseUnavailable, SourceErrorCategories.AuthenticationFailed });
    }
}
