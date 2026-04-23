using System.Text;
using AuthLab.Common.Entities;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

namespace AuthLab.Features.Auth;

public static class AuthDependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddAuthFeature(IWebHostEnvironment environment) =>
            services.ConfigureOptions().AddAuthServices().AddJwtAuthAndAthz(environment);

        private IServiceCollection ConfigureOptions()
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

            services
                .Configure<PiiSecurityOptions>(options =>
                {
                    options.HashingKey =
                        Environment.GetEnvironmentVariable("PII_HASHING_KEY")
                        ?? throw new ArgumentException(
                            $"{nameof(options.HashingKey)} is missing from config"
                        );
                })
                .AddOptions<PiiSecurityOptions>()
                .ValidateDataAnnotations()
                .ValidateOnStart();

            return services;
        }

        private IServiceCollection AddAuthServices()
        {
            // Scoped
            services.AddScoped<LoginService>();
            services.AddScoped<OnboardService>();
            services.AddScoped<VerifyOtpService>();
            services.AddScoped<GoogleLoginService>();

            // Singleton
            services.AddSingleton<TokenGenerator>();
            services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
            services.AddSingleton<CryptographyService>();

            return services;
        }

        private IServiceCollection AddJwtAuthAndAthz(IWebHostEnvironment environment)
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
                    beareOptions.RequireHttpsMetadata = environment.IsProduction();

                    beareOptions.TokenValidationParameters = new TokenValidationParameters
                    {
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey)),
                        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                        RoleClaimType = System.Security.Claims.ClaimTypes.Role,

                        ValidIssuer = issuer,
                        ValidAudience = audience,

                        //
                        ValidateIssuerSigningKey = true
                    };

                    beareOptions.Events = new JwtBearerEvents
                    {
                        OnMessageReceived = ctx =>
                        {
                            // get token from cookie
                            ctx.Token = ctx.Request.Cookies[AuthCookies.AccessToken];
                            return Task.CompletedTask;
                        },
                        OnAuthenticationFailed = ctx =>
                        {
                            if (ctx.Exception.GetType() == typeof(SecurityTokenNotYetValidException))
                            {
                                ctx.Response.Cookies.Append(key: "token_expired", "true");
                            }

                            return Task.CompletedTask;
                        }
                    };
                });
            services.AddAuthorization();
            return services;
        }
    }
}

public static class JwtEnv
{
    public const string SecretKey = "JWT_SECRET_KEY";
    public const string Audience = "JWT_AUDIENCE";
    public const string Issuer = "JWT_iSSUER";
}
