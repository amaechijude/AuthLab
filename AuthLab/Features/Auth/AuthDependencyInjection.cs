using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace AuthLab.Features.Auth;

public static class AuthDependencyInjection
{
    private static IServiceCollection ConfigureOptions(this IServiceCollection services)
    {
        DotNetEnv.Env.TraversePath().Load();

        services
            .Configure<JwtOptions>(options =>
            {
                options.SecretKey =
                    Environment.GetEnvironmentVariable("JWT_SECRET_KEY")
                    ?? throw new ArgumentException(
                        $"{nameof(options.SecretKey)} is missing from config"
                    );

                options.Audience =
                    Environment.GetEnvironmentVariable("JWT_AUDIENCE")
                    ?? throw new ArgumentException(
                        $"{nameof(options.Audience)} is missing from config"
                    );

                options.Issuer =
                    Environment.GetEnvironmentVariable("JWT_iSSUER")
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

        return services;
    }

    private static IServiceCollection AddJwtAuthAndAthz(
        this IServiceCollection services,
        IHostEnvironment hostEnvironment
    )
    {
        DotNetEnv.Env.TraversePath().Load();
        var secretKey =
            Environment.GetEnvironmentVariable("JWT_SECRET_KEY")
            ?? throw new ArgumentException("secretKey is missing from config");
        var audience =
            Environment.GetEnvironmentVariable("JWT_AUDIENCE")
            ?? throw new ArgumentException($"JWT Audience is missing from config");

        var issuer =
            Environment.GetEnvironmentVariable("JWT_iSSUER")
            ?? throw new ArgumentException("JWT Issuer is missing from config");

        services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(beareOptions =>
            {
                beareOptions.RequireHttpsMetadata = hostEnvironment.IsProduction();

                beareOptions.TokenValidationParameters =
                    new Microsoft.IdentityModel.Tokens.TokenValidationParameters
                    {
                        IssuerSigningKey = new SymmetricSecurityKey(
                            Encoding.UTF8.GetBytes(secretKey)
                        ),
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
