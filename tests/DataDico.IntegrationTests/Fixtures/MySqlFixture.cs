using DataDico.Shared.Introspection;
using MySqlConnector;

namespace DataDico.IntegrationTests.Fixtures;

/// <summary>Cree les bases dd_sales / dd_hr et les comptes dd_reader (SELECT par schema) et dd_limited (une table).</summary>
public sealed class MySqlFixture : IAsyncLifetime
{
    public const string Variable = "DATADICO_TEST_MYSQL";
    public const string ReaderPassword = "Reader#Pwd-Sentinel-1";
    public const string LimitedPassword = "Limited#Pwd-2";

    public bool Available { get; private set; }
    private MySqlConnectionStringBuilder? _admin;

    public ConnectionSettings Settings(string user = "dd_reader", string? password = null, string? database = null) => new(
        "mysql", _admin!.Server, (int)_admin.Port, database, user,
        password ?? (user == "dd_reader" ? ReaderPassword : LimitedPassword), false, true);

    public async Task InitializeAsync()
    {
        var cs = Environment.GetEnvironmentVariable(Variable);
        if (string.IsNullOrWhiteSpace(cs)) return;
        _admin = new MySqlConnectionStringBuilder(cs) { AllowUserVariables = true };
        await WaitAsync();
        await ExecAsync($"""
            DROP DATABASE IF EXISTS dd_sales;
            DROP DATABASE IF EXISTS dd_hr;
            CREATE DATABASE dd_sales;
            CREATE DATABASE dd_hr;

            CREATE TABLE dd_sales.customer (
              id INT NOT NULL AUTO_INCREMENT COMMENT 'Identifiant',
              email VARCHAR(255) NOT NULL COMMENT 'Adresse de contact',
              name VARCHAR(100) NULL DEFAULT 'n/a',
              score DECIMAL(10,2) NULL,
              created_at DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
              email_domain VARCHAR(255) GENERATED ALWAYS AS (SUBSTRING_INDEX(email, '@', -1)) VIRTUAL,
              PRIMARY KEY (id),
              CONSTRAINT uq_customer_email UNIQUE (email)
            ) COMMENT = 'Clients';

            CREATE TABLE dd_sales.orders (
              id BIGINT NOT NULL,
              customer_id INT NOT NULL,
              order_date DATE NOT NULL,
              note TEXT NULL,
              PRIMARY KEY (id),
              CONSTRAINT fk_orders_customer FOREIGN KEY (customer_id) REFERENCES dd_sales.customer (id) ON DELETE CASCADE,
              INDEX ix_orders_date (order_date DESC),
              INDEX ix_orders_year ((YEAR(order_date)))
            );

            CREATE VIEW dd_sales.v_customer AS SELECT id, email FROM dd_sales.customer;

            CREATE TABLE dd_hr.customer (id INT NOT NULL PRIMARY KEY, label VARCHAR(50) NOT NULL);

            CREATE TABLE dd_sales.composite_parent (
              parent_first INT NOT NULL,
              parent_second INT NOT NULL,
              PRIMARY KEY (parent_second, parent_first)
            );
            CREATE TABLE dd_sales.`Order Line` (
              `select` INT NOT NULL,
              child_first INT NOT NULL,
              child_second INT NOT NULL,
              CONSTRAINT fk_order_line_composite FOREIGN KEY (child_second, child_first)
                REFERENCES dd_sales.composite_parent (parent_second, parent_first)
            );

            INSERT INTO dd_sales.customer (email, name) VALUES ('data-sentinel@example.com', 'Valeur-Metier-Sentinelle');

            DROP USER IF EXISTS 'dd_reader'@'%';
            DROP USER IF EXISTS 'dd_limited'@'%';
            CREATE USER 'dd_reader'@'%' IDENTIFIED BY '{ReaderPassword}';
            CREATE USER 'dd_limited'@'%' IDENTIFIED BY '{LimitedPassword}';
            GRANT SELECT, SHOW VIEW ON `dd\_sales`.* TO 'dd_reader'@'%';
            GRANT SELECT, SHOW VIEW ON `dd\_hr`.* TO 'dd_reader'@'%';
            GRANT SELECT ON dd_sales.customer TO 'dd_limited'@'%';
            FLUSH PRIVILEGES;
            """);
        Available = true;
    }

    private async Task WaitAsync()
    {
        for (var i = 0; ; i++)
        {
            try
            {
                await using var c = new MySqlConnection(_admin!.ConnectionString);
                await c.OpenAsync();
                return;
            }
            catch (MySqlException) when (i < 60)
            {
                await Task.Delay(1000);
            }
        }
    }

    public async Task ExecAsync(string sql)
    {
        await using var c = new MySqlConnection(_admin!.ConnectionString);
        await c.OpenAsync();
        await using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<List<string>> QueryStringsAsync(string sql)
    {
        await using var c = new MySqlConnection(_admin!.ConnectionString);
        await c.OpenAsync();
        await using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        var list = new List<string>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(r.IsDBNull(0) ? "" : r.GetString(0));
        return list;
    }

    public Task DisposeAsync() => Task.CompletedTask;
}

[CollectionDefinition("mysql")]
public sealed class MySqlCollection : ICollectionFixture<MySqlFixture>;
