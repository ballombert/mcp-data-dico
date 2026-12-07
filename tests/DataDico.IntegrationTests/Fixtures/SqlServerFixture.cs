using DataDico.Shared.Introspection;
using Microsoft.Data.SqlClient;

namespace DataDico.IntegrationTests.Fixtures;

/// <summary>Cree la base DataDicoTest (schemas sales / hr) et les connexions dd_reader (VIEW DEFINITION, sans SELECT) et dd_limited.</summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    public const string Variable = "DATADICO_TEST_MSSQL";
    public const string Database = "DataDicoTest";
    public const string ReaderPassword = "Reader#Pwd-Sentinel-1";
    public const string LimitedPassword = "Limited#Pwd-2x";

    private SqlConnectionStringBuilder? _admin;

    public ConnectionSettings Settings(string user = "dd_reader", string? password = null, string? database = Database)
    {
        var parts = _admin!.DataSource.Split(',');
        return new("sqlserver", parts[0], parts.Length > 1 ? int.Parse(parts[1]) : null, database, user,
            password ?? (user == "dd_reader" ? ReaderPassword : LimitedPassword), true, true);
    }

    public async Task InitializeAsync()
    {
        var cs = Environment.GetEnvironmentVariable(Variable);
        if (string.IsNullOrWhiteSpace(cs)) return;
        _admin = new SqlConnectionStringBuilder(cs);
        await WaitAsync();
        await ExecAsync($"""
            IF DB_ID('{Database}') IS NOT NULL BEGIN ALTER DATABASE [{Database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{Database}]; END;
            IF SUSER_ID('dd_reader') IS NOT NULL DROP LOGIN dd_reader;
            IF SUSER_ID('dd_limited') IS NOT NULL DROP LOGIN dd_limited;
            CREATE DATABASE [{Database}];
            CREATE LOGIN dd_reader WITH PASSWORD = '{ReaderPassword}', CHECK_POLICY = OFF;
            CREATE LOGIN dd_limited WITH PASSWORD = '{LimitedPassword}', CHECK_POLICY = OFF;
            """, "master");
        foreach (var batch in Batches)
            await ExecAsync(batch, Database);
    }

    private static readonly string[] Batches =
    [
        "CREATE SCHEMA sales",
        "CREATE SCHEMA hr",
        "CREATE TYPE sales.email_address FROM nvarchar(320) NOT NULL",
        """
        CREATE TABLE sales.customer (
          id INT IDENTITY(1,1) NOT NULL CONSTRAINT pk_customer PRIMARY KEY,
          email sales.email_address,
          name NVARCHAR(100) NULL CONSTRAINT df_customer_name DEFAULT (N'n/a'),
          score DECIMAL(10,2) NULL,
          created_at DATETIME2(3) NOT NULL CONSTRAINT df_customer_created DEFAULT (SYSUTCDATETIME()),
          notes NVARCHAR(MAX) NULL,
          email_upper AS UPPER(email),
          CONSTRAINT uq_customer_email UNIQUE (email)
        );
        CREATE TABLE sales.orders (
          id BIGINT NOT NULL CONSTRAINT pk_orders PRIMARY KEY,
          customer_id INT NOT NULL,
          order_date DATE NOT NULL,
          status VARCHAR(20) NULL,
          CONSTRAINT fk_orders_customer FOREIGN KEY (customer_id) REFERENCES sales.customer (id) ON DELETE CASCADE
        );
        CREATE INDEX ix_orders_date ON sales.orders (order_date DESC) INCLUDE (status);
        CREATE INDEX ix_orders_open ON sales.orders (customer_id) WHERE status = 'open';
        CREATE TABLE hr.customer (id INT NOT NULL CONSTRAINT pk_hr_customer PRIMARY KEY, label NVARCHAR(50) NOT NULL);
        CREATE TABLE sales.composite_parent (
          parent_first INT NOT NULL,
          parent_second INT NOT NULL,
          CONSTRAINT pk_composite_parent PRIMARY KEY (parent_second, parent_first)
        );
        CREATE TABLE sales.[Order Line] (
          [select] INT NOT NULL,
          child_first INT NOT NULL,
          child_second INT NOT NULL,
          CONSTRAINT fk_order_line_composite FOREIGN KEY (child_second, child_first)
            REFERENCES sales.composite_parent (parent_second, parent_first)
        );
        INSERT INTO sales.customer (email, name) VALUES (N'data-sentinel@example.com', N'Valeur-Metier-Sentinelle');
        """,
        "CREATE VIEW sales.v_customer AS SELECT id, email FROM sales.customer",
        """
        EXEC sys.sp_addextendedproperty N'MS_Description', N'Clients', N'SCHEMA', N'sales', N'TABLE', N'customer';
        EXEC sys.sp_addextendedproperty N'MS_Description', N'Adresse de contact', N'SCHEMA', N'sales', N'TABLE', N'customer', N'COLUMN', N'email';
        CREATE USER dd_reader FOR LOGIN dd_reader;
        CREATE USER dd_limited FOR LOGIN dd_limited;
        GRANT VIEW DEFINITION ON SCHEMA::sales TO dd_reader;
        GRANT VIEW DEFINITION ON SCHEMA::hr TO dd_reader;
        GRANT VIEW DEFINITION ON OBJECT::sales.customer TO dd_limited;
        """,
    ];

    private async Task WaitAsync()
    {
        for (var i = 0; ; i++)
        {
            try
            {
                await using var c = new SqlConnection(Builder("master"));
                await c.OpenAsync();
                return;
            }
            catch (SqlException) when (i < 90)
            {
                await Task.Delay(1000);
            }
        }
    }

    private string Builder(string database) => new SqlConnectionStringBuilder(_admin!.ConnectionString) { InitialCatalog = database }.ConnectionString;

    public async Task ExecAsync(string sql, string database = Database)
    {
        await using var c = new SqlConnection(Builder(database));
        await c.OpenAsync();
        await using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;
}

[CollectionDefinition("sqlserver")]
public sealed class SqlServerCollection : ICollectionFixture<SqlServerFixture>;
