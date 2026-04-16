using AuthLab.Features.ApiResponseFactory;
using Microsoft.AspNetCore.Mvc;

namespace AuthLab.Features.Auth;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder app)
    {
        var authGroup = app.MapGroup("auth").WithTags("Authentication");

        authGroup.MapPost(
            "register",
            async (
                [FromServices] RegisterService service,
                [FromBody] RegisterRequest request,
                CancellationToken ct
            ) =>
            {
                var response = await service.RegisterUserAsync(request, ct);
                return response.ToMinimalApiResult();
            }
        );

        authGroup.MapPost(
            "forgot-password",
            async (
                [FromServices] ForgotPasswordService service,
                [FromBody] ForgotPasswordRequest request,
                CancellationToken ct
            ) =>
            {
                var response = await service.HandleAsync(request, ct);
                return response.ToMinimalApiResult();
            }
        );

        authGroup.MapPost(
            "login",
            async (
                [FromServices] LoginService service,
                [FromBody] LoginRequest request,
                CancellationToken ct
            ) =>
            {
                var response = await service.LoginAsync(request, ct);
                return response.ToMinimalApiResult();
            }
        );
        authGroup.MapPost(
            "verify",
            async (
                [FromServices] VerifyOtpService service,
                [FromBody] ConfirmEmailRequest request,
                CancellationToken ct
            ) =>
            {
                var response = await service.ConfirmEmailAsync(request, ct);
                return response.ToMinimalApiResult();
            }
        );
        authGroup.MapPost(
            "reset-password",
            async (
                [FromServices] VerifyOtpService service,
                [FromBody] ResetPasswordRequest request,
                CancellationToken ct
            ) =>
            {
                var response = await service.ResetPasswordAsync(request, ct);
                return response.ToMinimalApiResult();
            }
        );
        return authGroup;
    }
}
