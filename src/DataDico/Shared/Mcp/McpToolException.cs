namespace DataDico.Shared.Mcp;

public sealed class McpToolException(
    string code,
    string message,
    object? details = null) : Exception(message)
{
    public string Code { get; } = code;
    public object? Details { get; } = details;
}
