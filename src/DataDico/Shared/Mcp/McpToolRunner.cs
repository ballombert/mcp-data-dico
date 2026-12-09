using System.Diagnostics;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using ModelContextProtocol.Protocol;

namespace DataDico.Shared.Mcp;

public sealed class McpToolRunner(ILogger<McpToolRunner> logger)
{
    public async Task<CallToolResult> RunAsync(
        string toolName,
        Func<CancellationToken, Task<object>> body,
        CancellationToken cancellationToken)
    {
        var correlationId = Guid.NewGuid().ToString("N");
        using var scope = logger.BeginScope(new Dictionary<string, object>
        {
            ["tool"] = toolName,
            ["correlationId"] = correlationId,
        });

        try
        {
            var startedAt = Stopwatch.GetTimestamp();
            var payload = await body(cancellationToken);
            var json = JsonSerializer.SerializeToElement(payload, McpJson.Options);
            var text = json.GetRawText();
            var count = json.TryGetProperty("items", out var items)
                && items.ValueKind == JsonValueKind.Array
                    ? items.GetArrayLength()
                    : 0;
            logger.LogInformation(
                "L'outil MCP a reussi en {DurationMs} ms avec {ItemCount} elements.",
                Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds,
                count);
            return new CallToolResult
            {
                Content = [new TextContentBlock { Text = text }],
                StructuredContent = json,
                IsError = false,
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (McpToolException ex)
        {
            logger.LogWarning("L'outil {ToolName} a retourne {ErrorCode}.", toolName, ex.Code);
            return Error(ex.Code, ex.Message, ex.Details, correlationId);
        }
        catch (Exception ex) when (IsCatalogBusy(ex))
        {
            logger.LogWarning("L'outil {ToolName} a retourne {ErrorCode}.", toolName, McpErrorCode.CatalogBusy);
            return Error(McpErrorCode.CatalogBusy, "Le catalogue est temporairement occupe.", null, correlationId);
        }
        catch (Exception ex) when (IsCatalogUnavailable(ex))
        {
            logger.LogWarning("L'outil {ToolName} a retourne {ErrorCode}.", toolName, McpErrorCode.CatalogUnavailable);
            return Error(McpErrorCode.CatalogUnavailable, "Le catalogue est indisponible.", null, correlationId);
        }
        catch (Exception ex)
        {
            logger.LogError("L'outil {ToolName} a echoue avec le type {ExceptionType}.",
                toolName, ex.GetType().FullName);
            return Error(McpErrorCode.Unexpected, "Une erreur inattendue est survenue.", null, correlationId);
        }
    }

    private static CallToolResult Error(string code, string message, object? details, string correlationId)
    {
        var payload = JsonSerializer.SerializeToElement(new
        {
            error = new
            {
                code,
                message,
                details,
                correlationId,
            }
        }, McpJson.Options);
        return new CallToolResult
        {
            Content = [new TextContentBlock { Text = payload.GetRawText() }],
            StructuredContent = null,
            IsError = true,
        };
    }

    private static bool IsCatalogBusy(Exception exception)
    {
        if (exception is SqliteException sqlite)
            return sqlite.SqliteErrorCode is 5 or 6
                || sqlite.SqliteExtendedErrorCode % 256 is 5 or 6;
        return exception.InnerException is not null && IsCatalogBusy(exception.InnerException);
    }

    private static bool IsCatalogUnavailable(Exception exception)
    {
        if (exception is SqliteException)
            return true;
        return exception.InnerException is not null && IsCatalogUnavailable(exception.InnerException);
    }
}
