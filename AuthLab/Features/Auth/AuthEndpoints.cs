using AuthLab.Features.ApiResponseFactory;
using AuthLab.Features.RateLimiting;
using Microsoft.AspNetCore.Mvc;

namespace AuthLab.Features.Auth;

public static class AuthEndpoints
{
    public static void MapAuthenticationEndpoints(this WebApplication app)
    {
        var authGroup = app.MapGroup("auth").WithTags("Authentication");

        authGroup
            .MapGet(
                "/profile",
                () =>
                    Results.Ok(
                        new
                        {
                            Name = " Amaechi",
                            Group = "Auth group",
                            Date = DateTimeOffset.UtcNow,
                        }
                    )
            )
            .RequireAuthorization();

        authGroup.MapPost(
            "register",
            async (
                [FromServices] OnboardService service,
                [FromBody] RegisterRequest? request,
                CancellationToken ct
            ) =>
            {
                if (request is null)
                    return Results.BadRequest(new { Message = "Invalid request payload." });

                var response = await service.RegisterUserAsync(request, ct);
                return response.ToMinimalApiResult();
            }
        );

        authGroup.MapPost(
            "forgot-password",
            async (
                [FromServices] OnboardService service,
                [FromBody] ForgotPasswordRequest? request,
                CancellationToken ct
            ) =>
            {
                if (request is null)
                    return Results.BadRequest(new { Message = "Invalid request payload." });

                var response = await service.ForgotPasswordAsync(request, ct);
                return response.ToMinimalApiResult();
            }
        );

        authGroup.MapPost(
            "login",
            async (
                [FromServices] LoginService service,
                [FromBody] LoginRequest? request,
                CancellationToken ct
            ) =>
            {
                if (request is null)
                    return Results.BadRequest(new { Message = "Invalid request payload." });
                var response = await service.LoginAsync(request, ct);
                return response.ToMinimalApiResult();
            }
        )
            .RequireRateLimiting(RateLimitPolicyKeys.loginTokenBucket);
        authGroup.MapPost(
            "verify",
            async (
                [FromServices] VerifyOtpService service,
                [FromBody] ConfirmEmailRequest? request,
                CancellationToken ct
            ) =>
            {
                if (request is null)
                    return Results.BadRequest(new { Message = "Invalid request payload." });

                var response = await service.ConfirmRegistrationEmailAsync(request, ct);
                return response.ToMinimalApiResult();
            }
        );
        authGroup.MapPost(
            "reset-password",
            async (
                [FromServices] VerifyOtpService service,
                [FromBody] ResetPasswordRequest? request,
                CancellationToken ct
            ) =>
            {
                if (request is null)
                    return Results.BadRequest(new { Message = "Invalid request payload." });

                var response = await service.ResetPasswordAsync(request, ct);
                return response.ToMinimalApiResult();
            }
        );

        authGroup.MapPost(
            "resend-otp",
            async (
                [FromServices] ResendOtpService service,
                [FromBody] ResendOtpRequest? request,
                CancellationToken ct
            ) =>
            {
                if (request is null)
                    return Results.BadRequest(new { Message = "Invalid request payload." });

                var response = await service.HandleAsync(request, ct);
                return response.ToMinimalApiResult();
            }
        );
    }
}
