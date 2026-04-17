using AuthLab.Common.Data;
using AuthLab.Entities;
using AuthLab.Features.ApiResponseFactory;
using AuthLab.Features.Cache;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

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

public class ForgotPasswordService(
    HybridCache hybridCache,
    AppDbContext context,
    IValidator<ForgotPasswordRequest> validator,
    ILogger<ForgotPasswordService> logger
)
{
    public async Task<ApiResponse<ForgotPasswordResponse>> HandleAsync(
        ForgotPasswordRequest request,
        CancellationToken ct
    )
    {
        var validationResult = await validator.ValidateAsync(request, cancellation: ct);
        if (!validationResult.IsValid)
            return ApiResponse<ForgotPasswordResponse>.Validation(validationResult.Errors);

        var user = await context
            .Users.AsNoTracking()
            .Select(s => new { s.Email, s.Id })
            .FirstOrDefaultAsync(u => u.Email == request.Email, cancellationToken: ct);

        if (user is null)
            return ApiResponse<ForgotPasswordResponse>.NotFound(
                "Account with this email does not exist"
            );

        var vCode = VerificationCode.Create(user.Id, OtpType.ResetPassword);
        context.VerificationCodes.Add(vCode);

        var cachekey = CacheKeys.VerificationCode(vCode.Id);
        await hybridCache.SetAsync(
            cachekey,
            vCode,
            cancellationToken: ct,
            options: new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(30),
                LocalCacheExpiration = TimeSpan.FromMinutes(20),
            }
        );

        await context.SaveChangesAsync(ct);

        // dispatch otp
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Your verification code is {code}", vCode.Value);

        return ApiResponse<ForgotPasswordResponse>.Success(
            new ForgotPasswordResponse("Check your email for otp", vCode.Id)
        );
    }
}
