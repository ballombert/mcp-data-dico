using DataDico.Shared.Introspection;
using DataDico.Shared.Operations;
using DataDico.Shared.Secrets;
using Microsoft.Extensions.Logging.Abstractions;

namespace DataDico.Tests.Shared;

public class SecretResolverTests
{
    [Fact]
    public void Environment_takes_precedence_over_file()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var file = Path.Combine(dir, "secrets.json");
            File.WriteAllText(file, """{"crm-prod":"from-file","other":"x"}""");
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            var sut = new SecretResolver(dir, v => v == "DATADICO_SECRET_CRM_PROD" ? "from-env" : null);
            Assert.Equal("from-env", sut.Resolve("crm-prod").Value);
            Assert.Equal("x", sut.Resolve("other").Value);
            Assert.Equal(SecretLookupStatus.Missing, sut.Resolve("absent").Status);
            Assert.Equal(SecretLookupStatus.Missing, sut.Resolve("../etc").Status);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Readable_by_others_store_is_refused()
    {
        if (OperatingSystem.IsWindows()) return;
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var file = Path.Combine(dir, "secrets.json");
            File.WriteAllText(file, """{"crm":"x"}""");
            File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.OtherRead);
            Assert.Equal(SecretLookupStatus.InvalidStore, new SecretResolver(dir, _ => null).Resolve("crm").Status);
        }
        finally { Directory.Delete(dir, true); }
    }
}

public class SourceErrorTests
{
    [Theory]
    [InlineData(1045, SourceErrorCategories.AuthenticationFailed)]
    [InlineData(1049, SourceErrorCategories.DatabaseUnavailable)]
    [InlineData(1044, SourceErrorCategories.InsufficientPermissions)]
    public void MySql_numbers_are_categorised(int number, string category) =>
        Assert.Equal(category, SourceErrors.CategorizeMySql(number));

    [Theory]
    [InlineData(18456, SourceErrorCategories.AuthenticationFailed)]
    [InlineData(4060, SourceErrorCategories.DatabaseUnavailable)]
    [InlineData(-2, SourceErrorCategories.Timeout)]
    [InlineData(53, SourceErrorCategories.Unreachable)]
    [InlineData(229, SourceErrorCategories.InsufficientPermissions)]
    [InlineData(99999, SourceErrorCategories.Unexpected)]
    public void SqlServer_numbers_are_categorised(int number, string category) =>
        Assert.Equal(category, SourceErrors.CategorizeSqlServer(number));

    [Fact]
    public void Driver_message_is_never_kept()
    {
        var ex = SourceErrors.Translate(new InvalidOperationException("outer", new TimeoutException("password=Sentinel")), default);
        Assert.Equal(SourceErrorCategories.Timeout, ex.Category);
        Assert.DoesNotContain("Sentinel", ex.ToString());
    }
}

public class OperationRegistryTests
{
    private static OperationRegistry Registry(TimeSpan? timeout = null) =>
        new(new OperationOptions { ExtractionTimeout = timeout ?? TimeSpan.FromMinutes(1) }, TimeProvider.System, NullLogger<OperationRegistry>.Instance);

    private static async Task<OperationSnapshot> WaitAsync(OperationContext op)
    {
        for (var i = 0; i < 500 && !OperationStates.IsFinal(op.ToSnapshot().State); i++) await Task.Delay(10);
        return op.ToSnapshot();
    }

    [Fact]
    public async Task State_transitions_pending_running_succeeded()
    {
        var gate = new TaskCompletionSource();
        var op = Registry().Start("extraction", Guid.NewGuid(), "S", async c =>
        {
            await gate.Task;
            return (true, []);
        });
        Assert.Contains(op.ToSnapshot().State, new[] { OperationStates.Pending, OperationStates.Running });
        gate.SetResult();
        var final = await WaitAsync(op);
        Assert.Equal(OperationStates.Succeeded, final.State);
        Assert.NotNull(final.EndedAt);
    }

    [Fact]
    public async Task Failed_operation_is_never_reported_succeeded()
    {
        var op = Registry().Start("extraction", Guid.NewGuid(), "S", c =>
        {
            c.Step(OperationSteps.ReadingColumns);
            throw new SourceException(SourceErrorCategories.Unreachable);
        });
        var final = await WaitAsync(op);
        Assert.Equal(OperationStates.Failed, final.State);
        Assert.Equal(SourceErrorCategories.Unreachable, final.Error!.Code);
        Assert.Equal(OperationSteps.ReadingColumns, final.Error.Step);
        Assert.False(string.IsNullOrEmpty(final.CorrelationId));
    }

    [Fact]
    public async Task Timeout_sets_failed_timeout_with_step()
    {
        var op = Registry(TimeSpan.FromMilliseconds(100)).Start("extraction", Guid.NewGuid(), "S", async c =>
        {
            c.Step(OperationSteps.ReadingIndexes);
            await Task.Delay(Timeout.Infinite, c.Token);
            return (true, []);
        });
        var final = await WaitAsync(op);
        Assert.Equal(OperationStates.Failed, final.State);
        Assert.Equal(SourceErrorCategories.Timeout, final.Error!.Code);
        Assert.Equal(OperationSteps.ReadingIndexes, final.Error.Step);
    }

    [Fact]
    public async Task Unexpected_exception_is_failed_without_message()
    {
        var op = Registry().Start("extraction", Guid.NewGuid(), "S", _ => throw new InvalidOperationException("Sentinel detail"));
        var final = await WaitAsync(op);
        Assert.Equal(SourceErrorCategories.Unexpected, final.Error!.Code);
        Assert.DoesNotContain("Sentinel", final.Error.Message);
    }
}
