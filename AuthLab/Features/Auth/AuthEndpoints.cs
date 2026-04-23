using AuthLab.Common.Data;
using AuthLab.Features.ApiResponseFactory;
using AuthLab.Features.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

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
                    return Results.BadRequest(
                        new ApiError("Bad Request", "Empty or null Request Body", 400)
                    );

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
                    return Results.BadRequest(
                        new ApiError("Bad Request", "Empty or null Request Body", 400)
                    );

                var response = await service.ForgotPasswordAsync(request, ct);
                return response.ToMinimalApiResult();
            }
        );

        authGroup
            .MapPost(
                "login",
                async (
                    [FromBody] LoginRequest? request,
                    [FromServices] LoginService service,
                    HttpContext httpContext,
                    IHostEnvironment env,
                    CancellationToken ct
                ) =>
                {
                    if (request is null)
                        return Results.BadRequest(
                            new ApiError("Bad Request", "Empty or null Request Body", 400)
                        );
                    var response = await service.LoginAsync(request, ct);

                    if (!response.IsSuccess || response.Data is null)
                        return response.ToMinimalApiResult();

                    // accesstoken
                    httpContext.Response.Cookies.Append(
                        key: AuthCookies.AccessToken,
                        value: response.Data.AccessToken,
                        options: GetCookieOptions(env)
                    );

                    //refreshtoken
                    httpContext.Response.Cookies.Append(
                        key: AuthCookies.RefreshToken,
                        value: response.Data.RefreshToken,
                        options: GetCookieOptions(env, true)
                    );
                    return Results.NoContent();
                }
            )
            .RequireRateLimiting(RateLimitPolicyKeys.loginTokenBucket);

        // google login
        authGroup
            .MapPost(
                "google",
                async (
                    [FromServices] GoogleLoginService googleLoginService,
                    [FromBody] GoogleLoginRequest? request,
                    HttpContext httpContext,
                    IHostEnvironment env,
                    CancellationToken ct
                ) =>
                {
                    if (request is null)
                        return Results.BadRequest(
                            new ApiError("Bad Request", "Empty or null Request Body", 400)
                        );

                    var response = await googleLoginService.GoogleLoginAsync(request, ct);

                    if (!response.IsSuccess || response.Data is null)
                        return response.ToMinimalApiResult();

                    // accesstoken
                    httpContext.Response.Cookies.Append(
                        key: "access_token",
                        value: response.Data.AccessToken,
                        options: GetCookieOptions(env)
                    );

                    //refreshtoken
                    httpContext.Response.Cookies.Append(
                        key: "refresh_token",
                        value: response.Data.RefreshToken,
                        options: GetCookieOptions(env, true)
                    );
                    return Results.NoContent();
                }
            )
            .RequireRateLimiting(RateLimitPolicyKeys.loginTokenBucket);

        // email comfirmation
        authGroup.MapPost(
            "verify",
            async (
                [FromServices] VerifyOtpService service,
                [FromBody] ConfirmEmailRequest? request,
                CancellationToken ct
            ) =>
            {
                if (request is null)
                    return Results.BadRequest(
                        new ApiError("Bad Request", "Empty or null Request Body", 400)
                    );

                var response = await service.ConfirmRegistrationEmailAsync(request, ct);
                return response.ToMinimalApiResult();
            }
        );

        // reset password
        authGroup.MapPost(
            "reset-password",
            async (
                [FromServices] VerifyOtpService service,
                [FromBody] ResetPasswordRequest? request,
                CancellationToken ct
            ) =>
            {
                if (request is null)
                    return Results.BadRequest(
                        new ApiError("Bad Request", "Empty or null Request Body", 400)
                    );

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
                    return Results.BadRequest(
                        new ApiError("Bad Request", "Empty or null Request Body", 400)
                    );

                var response = await service.HandleAsync(request, ct);
                return response.ToMinimalApiResult();
            }
        );

        authGroup.MapPost(
            "logout",
            async (AppDbContext context, HttpContext httpContext, CancellationToken ct) =>
            {
                var refreshToken = httpContext.Request.Cookies[AuthCookies.RefreshToken];
                if (!string.IsNullOrWhiteSpace(refreshToken))
                {
                    await context
                        .RefreshTokens.Where(rt => rt.Value == refreshToken)
                        .ExecuteDeleteAsync(cancellationToken: ct);
                }

                httpContext.Response.Cookies.Delete(AuthCookies.AccessToken);
                httpContext.Response.Cookies.Delete(AuthCookies.RefreshToken);

                return Results.NoContent();
            }
        );
    }

    private static CookieOptions GetCookieOptions(IHostEnvironment env, bool isrefresh = false)
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = env.IsProduction(),
            SameSite = env.IsProduction() ? SameSiteMode.Strict : SameSiteMode.Lax,
            Expires = isrefresh
                ? DateTimeOffset.UtcNow.AddDays(7)
                : DateTimeOffset.UtcNow.AddMinutes(JwtOptions.ExpiryInMinutes),
        };
    }
}
