using System.Text;
using AuthLab.Common.Entities;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

namespace AuthLab.Features.Auth;

public static class AuthDependencyInjection
{
    public static IServiceCollection AddAuthFeature(
        this IServiceCollection services,
        IHostEnvironment hostEnvironment
    )
    {
        return services.ConfigureOptions().AddAuthServices().AddJwtAuthAndAthz(hostEnvironment);
    }

    private static IServiceCollection ConfigureOptions(this IServiceCollection services)
    {
        DotNetEnv.Env.TraversePath().Load();

        services
            .Configure<JwtOptions>(options =>
            {
                options.SecretKey =
                    Environment.GetEnvironmentVariable(JwtEnv.SecretKey)
                    ?? throw new ArgumentException(
                        $"{nameof(options.SecretKey)} is missing from config"
                    );

                options.Audience =
                    Environment.GetEnvironmentVariable(JwtEnv.Audience)
                    ?? throw new ArgumentException(
                        $"{nameof(options.Audience)} is missing from config"
                    );

                options.Issuer =
                    Environment.GetEnvironmentVariable(JwtEnv.Issuer)
                    ?? throw new ArgumentException(
                        $"{nameof(options.Issuer)} is missing from config"
                    );
            })
            .AddOptions<JwtOptions>()
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services;
    }

    private static IServiceCollection AddAuthServices(this IServiceCollection services)
    {
        services.AddScoped<ForgotPasswordService>();
        services.AddScoped<LoginService>();
        services.AddScoped<RegisterService>();
        services.AddScoped<VerifyOtpService>();

        services.AddSingleton<TokenGenerator>();
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();

        return services;
    }

    private static IServiceCollection AddJwtAuthAndAthz(
        this IServiceCollection services,
        IHostEnvironment hostEnvironment
    )
    {
        DotNetEnv.Env.TraversePath().Load();
        var secretKey =
            Environment.GetEnvironmentVariable(JwtEnv.SecretKey)
            ?? throw new ArgumentException($"{JwtEnv.SecretKey} is missing from config");
        var audience =
            Environment.GetEnvironmentVariable(JwtEnv.Audience)
            ?? throw new ArgumentException($"{JwtEnv.Audience} is missing from config");

        var issuer =
            Environment.GetEnvironmentVariable(JwtEnv.Issuer)
            ?? throw new ArgumentException($"{JwtEnv.Issuer} is missing from config");

        services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(beareOptions =>
            {
                beareOptions.RequireHttpsMetadata = hostEnvironment.IsProduction();

                beareOptions.TokenValidationParameters = new TokenValidationParameters
                {
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey)),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    RoleClaimType = System.Security.Claims.ClaimTypes.Role,

                    ValidIssuer = issuer,
                    ValidAudience = audience,
                };

                beareOptions.Events = new JwtBearerEvents
                {
                    OnAuthenticationFailed = ctx =>
                    {
                        if (ctx.Exception.GetType() == typeof(SecurityTokenNotYetValidException))
                        {
                            ctx.Response.Cookies.Append(key: "token_expired", "true");
                        }
                        return Task.CompletedTask;
                    },
                };
            });
        services.AddAuthorization();
        return services;
    }
}

public static class JwtEnv
{
    public const string SecretKey = "JWT_SECRET_KEY";
    public const string Audience = "JWT_AUDIENCE";
    public const string Issuer = "JWT_iSSUER";
}
