using DataDico.Shared.Catalog;
using DataDico.Shared.Introspection;

namespace DataDico.Features.Sources.TestConnection;

public sealed record IntrospectionCheck(bool CanListSchemas, int VisibleSchemaCount);

public sealed record ConnectionTestResponse(bool Ok, string? Category, string Message, int? ProviderErrorCode,
    string? ServerVersion, IntrospectionCheck Introspection);

public sealed class TestConnectionHandler(ConnectionSettingsFactory settingsFactory, IIntrospectorFactory introspectors,
    ILogger<TestConnectionHandler> logger)
{
    public async Task<ConnectionTestResponse> HandleAsync(Source source, CancellationToken ct)
    {
        try
        {
            var settings = settingsFactory.Create(source);
            var result = await introspectors.For(source.Engine).TestAsync(settings, ct);
            return new(true, null, "Connexion etablie et metadonnees lisibles.", null, result.ServerVersion,
                new IntrospectionCheck(true, result.VisibleSchemaCount));
        }
        catch (SourceException ex)
        {
            logger.LogInformation("Test de connexion en echec : {Category} {ProviderErrorCode}", ex.Category, ex.ProviderErrorCode);
            return new(false, ex.Category, ex.Message, ex.ProviderErrorCode, null, new IntrospectionCheck(false, 0));
        }
    }
}
