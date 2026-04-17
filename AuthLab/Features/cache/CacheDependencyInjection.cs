namespace AuthLab.Features.cache;

public static class CacheDependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddCacheFeature()
        {
            return services.AddHybridCache();
        }

        private IServiceCollection AddHybridCache()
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
}
