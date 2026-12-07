namespace DataDico.IntegrationTests.Fixtures;

/// <summary>Test ignore si la base n'est pas configuree, sauf si DATADICO_REQUIRE_DB=1 (CI Docker : echec au lieu d'ignorer).</summary>
public sealed class MySqlFactAttribute() : FactAttribute
{
    public override string? Skip
    {
        get => Missing(MySqlFixture.Variable);
        set { }
    }

    internal static string? Missing(string variable) =>
        string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(variable)) && Environment.GetEnvironmentVariable("DATADICO_REQUIRE_DB") != "1"
            ? $"{variable} non defini."
            : null;
}

public sealed class SqlServerFactAttribute() : FactAttribute
{
    public override string? Skip
    {
        get => MySqlFactAttribute.Missing(SqlServerFixture.Variable);
        set { }
    }
}

public sealed class NullProgress : DataDico.Shared.Operations.IProgressReporter
{
    public List<string> Steps { get; } = [];
    public void Step(string step) => Steps.Add(step);
    public void Count(int objects, int columns) { }
}
