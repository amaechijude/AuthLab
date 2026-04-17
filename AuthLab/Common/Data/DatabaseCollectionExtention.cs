using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AuthLab.Common.Data;

public static class DatabaseServiceExxtension
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddDatabaseConfig() =>
            services.AddDatabase().AddDbOptions();

        private IServiceCollection AddDatabase()
        {
            services.AddDbContext<AppDbContext>(
                (sp, options) =>
                {
                    var db = sp.GetRequiredService<IOptions<DatabaseSettings>>().Value;

                    var connectionString =
                        $"Host={db.Host};Database={db.Name};Username={db.Username};Password={db.Password};Port={db.Port}";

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
                }
            );
            return services;
        }

        private IServiceCollection AddDbOptions()
        {
            services
                .Configure<DatabaseSettings>(options =>
                {
                    DotNetEnv.Env.TraversePath().Load();

                    options.Host =
                        Environment.GetEnvironmentVariable(DatabaseEnv.Host)
                        ?? throw new ArgumentException(
                            $"Database {DatabaseEnv.Host} is missing from config"
                        );

                    options.Username =
                        Environment.GetEnvironmentVariable(DatabaseEnv.Username)
                        ?? throw new ArgumentException(
                            $"Database {DatabaseEnv.Username} is missing from config"
                        );

                    options.Password =
                        Environment.GetEnvironmentVariable(DatabaseEnv.Password)
                        ?? throw new ArgumentException(
                            $"Database {DatabaseEnv.Password} is missing from config"
                        );

                    options.Name =
                        Environment.GetEnvironmentVariable(DatabaseEnv.Name)
                        ?? throw new ArgumentException(
                            $"Database {DatabaseEnv.Name} is missing from config"
                        );

                    options.Port =
                        Environment.GetEnvironmentVariable(DatabaseEnv.Port)
                        ?? throw new ArgumentException(
                            $"Database {DatabaseEnv.Port} is missing from config"
                        );
                })
                .AddOptions<DatabaseSettings>()
                .ValidateDataAnnotations()
                .ValidateOnStart();

            return services;
        }
    }
}

public static class DatabaseEnv
{
    public const string Host = "DB_HOST";
    public const string Name = "DB_NAME";
    public const string Username = "DB_USERNAME";
    public const string Password = "DB_PASSWORD";
    public const string Port = "DB_PORT";
}

public sealed class DatabaseSettings
{
    [MinLength(4)]
    public string Host { get; set; } = string.Empty;

    [MinLength(4)]
    public string Name { get; set; } = string.Empty;

    [MinLength(4)]
    public string Username { get; set; } = string.Empty;

    [MinLength(4)]
    public string Password { get; set; } = string.Empty;

    [MinLength(4)]
    public string Port { get; set; } = string.Empty;
}
