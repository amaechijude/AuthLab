namespace AuthLab.Features.cache;

public static class CacheDependencyInjection
{
    public static IServiceCollection AddCacheFeature(this IServiceCollection services)
    {
        return services.AddHybridCache();
    }

    private static IServiceCollection AddHybridCache(this IServiceCollection services)
    {
        services.AddHybridCache(options =>
        {
            options.DefaultEntryOptions =
                new Microsoft.Extensions.Caching.Hybrid.HybridCacheEntryOptions
                {
                    LocalCacheExpiration = TimeSpan.FromMinutes(20),
                    Expiration = TimeSpan.FromMinutes(30),
                };
        });

        return services;
    }
}
