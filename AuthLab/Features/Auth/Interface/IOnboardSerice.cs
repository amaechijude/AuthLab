using AuthLab.Features.ApiResponseFactory;

namespace AuthLab.Features.Auth.Interface;

public interface IOnboardService
{
    Task<ApiResponse<RegisterResponse>> RegisterUserAsync(
        RegisterRequest request,
        CancellationToken ct
    );

    Task<ApiResponse<ForgotPasswordResponse>> ForgotPasswordAsync(
        ForgotPasswordRequest request,
        CancellationToken ct
    );
}