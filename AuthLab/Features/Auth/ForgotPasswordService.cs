using AuthLab.Common.Entities;
using AuthLab.Features.ApiResponseFactory;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace AuthLab.Features.Auth;

public sealed record ForgotPasswordRequest(string Email);

public sealed record ForgotPasswordResponse(string Message, Guid OtpId);

public class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator()
    {
        RuleFor(f => f.Email).NotEmpty().EmailAddress();
    }
}

public sealed partial class OnboardService
{
    public async Task<ApiResponse<ForgotPasswordResponse>> ForgotPasswordAsync(
        ForgotPasswordRequest request,
        CancellationToken ct
    )
    {
        var forgotPasswordValidator = new ForgotPasswordRequestValidator();

        var validationResult = await forgotPasswordValidator.ValidateAsync(
            request,
            cancellation: ct
        );
        if (!validationResult.IsValid)
            return ApiResponse<ForgotPasswordResponse>.Validation(validationResult.Errors);

        var user = await context
            .Users.AsNoTracking()
            .Select(s => new { s.Id, s.Email })
            .FirstOrDefaultAsync(u => u.Email == request.Email, cancellationToken: ct);

        if (user is null)
            return ApiResponse<ForgotPasswordResponse>.NotFound(
                "Account with this email does not exist"
            );

        var (otpId, plainOtp) = await GenerateAndAddOtpToDbAndCache(
            user.Id,
            OtpType.Registration,
            request.Email,
            ct
        );

        await context.SaveChangesAsync(ct);

        // dispatch otp // dispatch otp
        await DispatchOtp(
            subject: "Registration Verificat",
            plainOtp: plainOtp,
            email: user.Email,
            ct
        );

        return ApiResponse<ForgotPasswordResponse>.Success(
            new ForgotPasswordResponse("Check your email for otp", otpId)
        );
    }
}
