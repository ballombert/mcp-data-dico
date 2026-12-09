using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DataDico.Shared.Catalog;

public static class CatalogServiceCollectionExtensions
{
    public static IServiceCollection AddCatalog(this IServiceCollection services, string dataDir)
    {
        services.AddSingleton(new CatalogDatabase(dataDir));
        services.AddDbContext<CatalogDbContext>((sp, options) =>
        {
            sp.GetRequiredService<CatalogDatabase>().Configure(options);
            options.AddInterceptors(sp.GetServices<IInterceptor>());
        });
        return services;
    }
}
