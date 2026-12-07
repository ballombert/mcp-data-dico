using DataDico.Shared.Introspection;

namespace DataDico.Shared.Operations;

public sealed class OperationOptions
{
    public TimeSpan ExtractionTimeout { get; set; } = TimeSpan.FromMinutes(10);
    public int MaxRetained { get; set; } = 100;
}

public sealed class OperationRegistry(OperationOptions options, TimeProvider time, ILogger<OperationRegistry> logger)
{
    private readonly object _gate = new();
    private readonly LinkedList<OperationContext> _operations = new();

    public OperationContext Start(string kind, Guid sourceId, string sourceName,
        Func<OperationContext, Task<(bool Complete, IReadOnlyList<string> Warnings)>> work)
    {
        var context = new OperationContext(Guid.NewGuid(), kind, sourceId, sourceName, options.ExtractionTimeout, time);
        lock (_gate)
        {
            _operations.AddFirst(context);
            while (_operations.Count > options.MaxRetained)
            {
                var last = _operations.Last!.Value;
                if (!OperationStates.IsFinal(last.ToSnapshot().State)) break;
                _operations.RemoveLast();
            }
        }
        _ = Task.Run(() => RunAsync(context, work));
        return context;
    }

    private async Task RunAsync(OperationContext context,
        Func<OperationContext, Task<(bool Complete, IReadOnlyList<string> Warnings)>> work)
    {
        // Correlation dans le message lui-meme : visible quel que soit le formateur de logs (US-36).
        using var scope = logger.BeginScope("operation={OperationId} correlation={CorrelationId}", context.Id, context.CorrelationId);
        logger.LogInformation("Operation {OperationId} {Kind} demarree pour la source {SourceId} correlation={CorrelationId}",
            context.Id, context.Kind, context.SourceId, context.CorrelationId);
        context.MarkRunning();
        try
        {
            var (complete, warnings) = await work(context);
            context.Succeed(complete, warnings);
        }
        catch (OperationCanceledException) when (context.UserCancelled)
        {
            context.MarkCancelled();
        }
        catch (OperationCanceledException)
        {
            context.Fail(SourceErrorCategories.Timeout, SourceErrors.MessageFor(SourceErrorCategories.Timeout), null);
        }
        catch (SourceException ex)
        {
            context.Fail(ex.Category, ex.Message, ex.ProviderErrorCode);
        }
        catch (Exception ex)
        {
            logger.LogError("Operation {OperationId} en echec inattendu {ExceptionType} correlation={CorrelationId}",
                context.Id, ex.GetType().FullName, context.CorrelationId);
            context.Fail(SourceErrorCategories.Unexpected, SourceErrors.MessageFor(SourceErrorCategories.Unexpected), null);
        }
        var final = context.ToSnapshot();
        logger.LogInformation("Operation {OperationId} terminee : {State} etape={Step} objets={Objects} colonnes={Columns} erreur={ErrorCode} correlation={CorrelationId}",
            context.Id, final.State, final.Step, final.Counters.Objects, final.Counters.Columns, final.Error?.Code, context.CorrelationId);
    }

    public OperationContext? Find(Guid id)
    {
        lock (_gate) return _operations.FirstOrDefault(o => o.Id == id);
    }

    public IReadOnlyList<OperationSnapshot> List(Guid? sourceId)
    {
        lock (_gate)
            return _operations.Where(o => sourceId is null || o.SourceId == sourceId)
                .Select(o => o.ToSnapshot()).ToList();
    }

    /// <summary>Retourne null si l'annulation est prise en compte, sinon l'etat final.</summary>
    public string? Cancel(OperationContext context) => context.RequestCancel();
}
