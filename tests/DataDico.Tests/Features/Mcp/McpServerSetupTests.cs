using DataDico.Shared.Mcp;
using DataDico.Tests.Support;

namespace DataDico.Tests.Features.Mcp;

public class McpServerSetupTests
{
    [Fact]
    public async Task In_memory_client_lists_same_tools_as_stdio()
    {
        await using var server = await McpInMemory.CreateAsync();
        var actual = await server.Client.ListToolsAsync();
        Assert.Equal(
            McpToolNames.Delivered.OrderBy(name => name),
            actual.Select(tool => tool.Name).OrderBy(name => name));
    }
}
