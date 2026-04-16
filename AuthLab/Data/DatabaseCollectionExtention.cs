using Microsoft.EntityFrameworkCore;

namespace AuthLab.Data;

public static class DatabaseServiceExxtension
{
    public static IServiceCollection AddDatabaseConfig(this IServiceCollection services)
    {
        DotNetEnv.Env.TraversePath().Load();

        string connectionString =
            Environment.GetEnvironmentVariable("CONNECTION_STRING")
            ?? throw new ArgumentException("Connection String");

        services.AddDbContext<AppDbContext>(options =>
        {
            options.UseNpgsql(
                connectionString,
                npgsqlOptions =>
                {
                    npgsqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(30),
                        errorCodesToAdd: null
                    );
                }
            );
        });

        return services;
    }
}
