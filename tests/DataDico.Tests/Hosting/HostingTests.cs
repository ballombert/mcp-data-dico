using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DataDico.Features.Hosting.Startup;
using DataDico.Shared.Catalog;
using DataDico.Tests.Infrastructure;
using Microsoft.Data.Sqlite;

namespace DataDico.Tests.Hosting;

public class CommandLineTests
{
    [Fact]
    public void Defaults_to_serve_on_default_port()
    {
        var options = CommandLine.Parse([]);
        Assert.Equal(CommandKind.Serve, options.Command);
        Assert.Equal(CommandLine.DefaultPort, options.Port);
        Assert.Null(options.DataDir);
    }

    [Fact]
    public void Parses_options()
    {
        var options = CommandLine.Parse(["serve", "--data-dir", "/tmp/x", "--port", "6000"]);
        Assert.Equal("/tmp/x", options.DataDir);
        Assert.Equal(6000, options.Port);
        Assert.Equal(CommandKind.Version, CommandLine.Parse(["--version"]).Command);
    }

    [Theory]
    [InlineData("--port", "80")]
    [InlineData("--port", "abc")]
    [InlineData("--port")]
    [InlineData("--bogus")]
    [InlineData("mcp")]
    public void Invalid_arguments_throw(params string[] args) =>
        Assert.Throws<CommandLineException>(() => CommandLine.Parse(args));

    [Fact]
    public void Data_dir_precedence_is_cli_then_env()
    {
        Assert.Equal(Path.GetFullPath("cli"), DataDirectory.Resolve("cli", _ => "env"));
        Assert.Equal(Path.GetFullPath("env"), DataDirectory.Resolve(null, v => v == DataDirectory.EnvironmentVariable ? "env" : null));
    }

    [Fact]
    public void Data_dir_is_private()
    {
        if (OperatingSystem.IsWindows()) return;
        var dir = Path.Combine(Path.GetTempPath(), "datadico-perm-" + Guid.NewGuid().ToString("N"));
        try
        {
            DataDirectory.Ensure(dir);
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(dir));
        }
        finally { Directory.Delete(dir, true); }
    }
}

public class StartupTests
{
    [Fact]
    public async Task Health_reports_version_and_schema()
    {
        await using var app = await TestApp.StartAsync();
        var health = await app.Client.GetFromJsonAsync<JsonElement>("/api/health");
        Assert.Equal("ok", health.GetProperty("status").GetString());
        Assert.EndsWith("_Initial", health.GetProperty("catalogSchemaVersion").GetString());
        Assert.True(File.Exists(Path.Combine(app.DataDir, "catalog.db")));
    }

    [Fact]
    public async Task Catalog_from_newer_version_is_refused()
    {
        var dir = Directory.CreateTempSubdirectory("datadico-newer-").FullName;
        try
        {
            await (await TestApp.StartAsync(dir)).DisposeAsync();
            using (var connection = new SqliteConnection($"Data Source={Path.Combine(dir, "catalog.db")};Pooling=false"))
            {
                connection.Open();
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "INSERT INTO __EFMigrationsHistory VALUES ('29991231000000_Future', '99.0.0')";
                cmd.ExecuteNonQuery();
            }
            await Assert.ThrowsAsync<CatalogTooNewException>(() => TestApp.StartAsync(dir));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(dir, true);
        }
    }
}
