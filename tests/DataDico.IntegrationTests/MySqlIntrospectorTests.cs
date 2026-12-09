using DataDico.IntegrationTests.Fixtures;
using DataDico.Shared.Catalog;
using DataDico.Shared.Introspection;
using DataDico.Shared.Introspection.MySql;
using DataDico.Shared.Sync;

namespace DataDico.IntegrationTests;

[Collection("mysql")]
public class MySqlIntrospectorTests(MySqlFixture db)
{
    private readonly MySqlIntrospector _sut = new();
    private static readonly string[] Scope = ["dd_hr", "dd_sales"];

    [MySqlFact]
    public async Task Test_reports_version_and_visible_schemas()
    {
        var result = await _sut.TestAsync(db.Settings(), default);
        Assert.StartsWith("8.", result.ServerVersion);
        Assert.Equal(2, result.VisibleSchemaCount);
        var schemas = await _sut.ListSchemasAsync(db.Settings(), default);
        Assert.All(schemas, s => Assert.True(s.CompletenessProven, s.Name));
    }

    [MySqlFact]
    public async Task Extracts_expected_metadata()
    {
        var progress = new NullProgress();
        var result = await _sut.ExtractAsync(db.Settings(), Scope, progress, default);
        Assert.True(result.Complete, string.Join(",", result.Warnings));
        var objects = result.Objects;
        Assert.Equal(6, objects.Count);

        var customer = objects.Object("dd_sales", "customer");
        Assert.Equal("table", customer.Kind);
        Assert.Equal("Clients", customer.Comment);
        Assert.Equal(["id", "email", "name", "score", "created_at", "email_domain"], customer.Columns!.Select(c => c.Name!));
        Assert.True(customer.Column("id").IsIdentity);
        Assert.Equal("Adresse de contact", customer.Column("email").Comment);
        Assert.Equal("varchar(255)", customer.Column("email").NativeType);
        Assert.Equal(255, customer.Column("email").MaxLength);
        Assert.False(customer.Column("email").IsNullable);
        Assert.Equal("n/a", customer.Column("name").DefaultValue);
        Assert.Equal((10, 2), (customer.Column("score").Precision, customer.Column("score").Scale));
        Assert.True(customer.Column("email_domain").IsComputed);
        Assert.Contains("substring_index", customer.Column("email_domain").ComputedExpression!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(["id"], customer.PrimaryKey!.Columns!);
        Assert.Contains(customer.UniqueConstraints!, u => u.Name == "uq_customer_email" && u.Columns!.SequenceEqual(["email"]));

        var orders = objects.Object("dd_sales", "orders");
        var fk = Assert.Single(orders.ForeignKeys!);
        Assert.Equal(("fk_orders_customer", "dd_sales", "customer", "CASCADE"), (fk.Name, fk.ReferencedSchema, fk.ReferencedObject, fk.OnDelete));
        var desc = Assert.Single(orders.Indexes!, i => i.Name == "ix_orders_date");
        Assert.True(desc.Columns![0].IsDescending);
        var functional = Assert.Single(orders.Indexes!, i => i.Name == "ix_orders_year");
        Assert.NotNull(functional.Columns![0].Expression);

        Assert.Equal("view", objects.Object("dd_sales", "v_customer").Kind);
        Assert.Equal("table", objects.Object("dd_hr", "customer").Kind);

        var doc = ExtractionAssertions.Document("mysql", null, result.ServerVersion, result, Scope);
        ExtractionAssertions.AssertExportable(doc, MySqlFixture.ReaderPassword, "dd_reader");
        Assert.Contains("reading-indexes", progress.Steps);
    }

    [MySqlFact]
    public async Task Preserves_quoted_names_and_homonyms()
    {
        var result = await _sut.ExtractAsync(db.Settings(), Scope, new NullProgress(), default);

        var quoted = result.Objects.Object("dd_sales", "Order Line");
        Assert.Equal("table", quoted.Kind);
        Assert.Equal(["select", "child_first", "child_second"], quoted.Columns!.Select(c => c.Name));
        Assert.Equal(["id", "label"], result.Objects.Object("dd_hr", "customer").Columns!.Select(c => c.Name));
        Assert.Equal(["id", "email", "name", "score", "created_at", "email_domain"],
            result.Objects.Object("dd_sales", "customer").Columns!.Select(c => c.Name));
    }

    [MySqlFact]
    public async Task Preserves_composite_fk_order()
    {
        var result = await _sut.ExtractAsync(db.Settings(), Scope, new NullProgress(), default);

        var parent = result.Objects.Object("dd_sales", "composite_parent");
        Assert.Equal(["parent_first", "parent_second"], parent.Columns!.Select(c => c.Name));
        Assert.Equal(["parent_second", "parent_first"], parent.PrimaryKey!.Columns);
        var child = result.Objects.Object("dd_sales", "Order Line");
        Assert.Equal(["select", "child_first", "child_second"], child.Columns!.Select(c => c.Name));
        var fk = Assert.Single(child.ForeignKeys!);
        Assert.Equal(("fk_order_line_composite", "dd_sales", "composite_parent"), (fk.Name, fk.ReferencedSchema, fk.ReferencedObject));
        Assert.Equal(["child_second", "child_first"], fk.Columns);
        Assert.Equal(["parent_second", "parent_first"], fk.ReferencedColumns);
    }

    [MySqlFact]
    public async Task Extraction_uses_only_catalog_queries()
    {
        await db.ExecAsync("""
            SET GLOBAL log_output = 'TABLE';
            TRUNCATE TABLE mysql.general_log;
            SET GLOBAL general_log = 'ON';
            """);
        List<string> statements;
        try
        {
            await _sut.ExtractAsync(db.Settings(), Scope, new NullProgress(), default);
        }
        finally
        {
            await db.ExecAsync("SET GLOBAL general_log = 'OFF';");
        }
        statements = await db.QueryStringsAsync("""
            SELECT CONVERT(argument USING utf8mb4) FROM mysql.general_log
            WHERE user_host LIKE 'dd_reader[%' AND command_type = 'Query'
            """);
        Assert.NotEmpty(statements);
        Assert.All(statements, sql =>
        {
            Assert.DoesNotMatch(@"(?i)\bfrom\s+`?dd_(sales|hr)`?\.", sql);
            Assert.DoesNotMatch(@"(?i)\b(insert|update|delete|create|alter|drop)\b", sql);
        });
    }

    [MySqlFact]
    public async Task Limited_user_cannot_extract_invisible_schema()
    {
        var ex = await Assert.ThrowsAsync<SourceException>(() =>
            _sut.ExtractAsync(db.Settings("dd_limited"), ["dd_hr"], new NullProgress(), default));
        Assert.Equal(SourceErrorCategories.SchemaInaccessible, ex.Category);
    }

    [MySqlFact]
    public async Task Limited_user_partial_grant_marks_snapshot_incomplete()
    {
        var result = await _sut.ExtractAsync(db.Settings("dd_limited"), ["dd_sales"], new NullProgress(), default);
        Assert.False(result.Complete);
        Assert.Contains("completeness-not-proven:dd_sales", result.Warnings);
        Assert.Equal("customer", Assert.Single(result.Objects).Name);
        var document = ExtractionAssertions.Document("mysql", null, result.ServerVersion, result, ["dd_sales"]);
        var preview = ImportPlanner.Build(document, null,
            [new CatalogObject { Schema = "dd_sales", Name = "orders", Status = CatalogStatus.Active }], []).Diff;
        Assert.False(preview.Retirement.Applied);
        Assert.Equal(1, preview.Retirement.Conflicts);
        Assert.DoesNotContain(preview.Items, item => item.Change == ChangeKinds.Retired);
    }

    [MySqlFact]
    public async Task Wildcard_grant_does_not_prove_completeness()
    {
        await db.ExecAsync("""
            DROP USER IF EXISTS 'dd_wild'@'%';
            CREATE USER 'dd_wild'@'%' IDENTIFIED BY 'Wild#Pwd-3';
            GRANT SELECT ON `dd_sales`.* TO 'dd_wild'@'%';
            """);
        var schemas = await _sut.ListSchemasAsync(db.Settings("dd_wild", "Wild#Pwd-3"), default);
        Assert.False(Assert.Single(schemas, s => s.Name == "dd_sales").CompletenessProven);
    }

    [MySqlFact]
    public async Task Wrong_password_is_authentication_failed()
    {
        var ex = await Assert.ThrowsAsync<SourceException>(() => _sut.TestAsync(db.Settings(password: "wrong-Sentinel-pwd"), default));
        Assert.Equal(SourceErrorCategories.AuthenticationFailed, ex.Category);
        Assert.DoesNotContain("wrong-Sentinel-pwd", ex.ToString());
    }

    [MySqlFact]
    public async Task Unknown_host_is_unreachable()
    {
        var settings = db.Settings() with { Host = "127.0.0.1", Port = 1, ConnectTimeout = TimeSpan.FromSeconds(3) };
        var ex = await Assert.ThrowsAsync<SourceException>(() => _sut.TestAsync(settings, default));
        Assert.Equal(SourceErrorCategories.Unreachable, ex.Category);
    }

    [MySqlFact]
    public async Task Unknown_database_is_reported()
    {
        var ex = await Assert.ThrowsAsync<SourceException>(() => _sut.TestAsync(db.Settings(database: "dd_missing"), default));
        Assert.Contains(ex.Category, new[] { SourceErrorCategories.DatabaseUnavailable, SourceErrorCategories.InsufficientPermissions });
    }

    [MySqlFact]
    public async Task Cancellation_is_observed()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _sut.ExtractAsync(db.Settings(), Scope, new NullProgress(), cts.Token));
    }
}
