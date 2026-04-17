using AuthLab.Common.Data;
using AuthLab.Common.Entities;
using AuthLab.Features.ApiResponseFactory;
using AuthLab.Features.Cache;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace AuthLab.Features.Auth;

public sealed record ConfirmEmailRequest(string OtpId, string OtpValue);

public sealed record ResetPasswordRequest(
    string OtpId,
    string OtpValue,
    string Password,
    string ConfirmPassword
);

public sealed record VerifyOtpResponse(string Message);

public class ResetPassowrdValidator : AbstractValidator<ResetPasswordRequest>
{
    private bool IsValidGuid(string id) => Guid.TryParse(id, out _);

    public ResetPassowrdValidator()
    {
        RuleFor(r => r.OtpId).NotEmpty().Must(IsValidGuid).WithMessage("Invalid OtpId");

        RuleFor(r => r.OtpValue).NotEmpty().MinimumLength(6);

        RuleFor(x => x.Password)
            .MinimumLength(8)
            .MaximumLength(70)
            .Matches("[A-Z]")
            .WithMessage("Must contain an uppercase letter")
            .Matches("[a-z]")
            .WithMessage("Must contain a lowercase letter")
            .Matches("[0-9]")
            .WithMessage("Must contain a number")
            .Matches("[^a-zA-Z0-9]")
            .WithMessage("Must contain a special character");

        RuleFor(r => r.ConfirmPassword)
            .Equal(r => r.Password)
            .When(x => !string.IsNullOrWhiteSpace(x.ConfirmPassword));
    }
}

public class VerifyOtpService(
    HybridCache hybridCache,
    CryptographyService cryptographyService,
    IPasswordHasher<User> passwordHasher,
    AppDbContext context,
    IValidator<ResetPasswordRequest> validator,
    ILogger<VerifyOtpService> logger
)
{
    public async Task<ApiResponse<VerifyOtpResponse>> ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken ct
    )
    {
        var validationResult = await validator.ValidateAsync(request, cancellation: ct);
        if (!validationResult.IsValid)
            return ApiResponse<VerifyOtpResponse>.Validation(validationResult.Errors);

        var vCode = await GetAndValidateOtpCode(
            request.OtpId.Trim(),
            OtpType.ResetPassword,
            request.OtpValue.Trim(),
            ct
        );
        if (vCode is null)
        {
            return ApiResponse<VerifyOtpResponse>.BadRequest("Expired or invalid Otp");
        }

        var user = await context.Users.FindAsync([vCode.Id], cancellationToken: ct);

        if (user is null)
        {
            return ApiResponse<VerifyOtpResponse>.BadRequest("Expired or invalid Otp");
        }

        var newHashedPassword = passwordHasher.HashPassword(user, request.Password);

        user.AddPasswordHash(newHashedPassword);
        await context.SaveChangesAsync(ct);

        await DeleteVerificationCode(vCode.Id, ct);

        return ApiResponse<VerifyOtpResponse>.Success(
            new VerifyOtpResponse("Password Reset successfull")
        );
    }

    public async Task<ApiResponse<VerifyOtpResponse>> ConfirmRegistrationEmailAsync(
        ConfirmEmailRequest request,
        CancellationToken ct
    )
    {
        var otp = request.OtpValue.Trim();
        var otpId = request.OtpId.Trim();

        if (string.IsNullOrWhiteSpace(otp) || string.IsNullOrWhiteSpace(otpId))
            return ApiResponse<VerifyOtpResponse>.BadRequest("Invalid Otp");

        var vCode = await GetAndValidateOtpCode(otpId, OtpType.Registration, otp, ct);
        if (vCode is null)
        {
            return ApiResponse<VerifyOtpResponse>.BadRequest("Expired or invalid Otp");
        }

        var user = await context.Users.FindAsync([vCode.Id], cancellationToken: ct);
        if (user is null)
        {
            return ApiResponse<VerifyOtpResponse>.BadRequest("Expired or invalid Otp");
        }
        user.MarkEmailConfirmed();

        await DeleteVerificationCode(vCode.Id, ct);

        await context.SaveChangesAsync(ct);

        return ApiResponse<VerifyOtpResponse>.Success(
            new VerifyOtpResponse("Email confirmed, you can now login")
        );
    }

    private async Task<OtpCode?> GetAndValidateOtpCode(
        string otpId,
        OtpType otpType,
        string userSubmittedOtp,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(otpId))
            return null;

        if (!Guid.TryParse(otpId, out var id))
            return null;

        var cacheKey = CacheKeys.VerificationCode(id);

        // check cache with db fallback
        var vCodeCache = await hybridCache.GetOrCreateAsync(
            key: cacheKey,
            factory: async ctn =>
                await context
                    .VerificationCodes.AsNoTracking()
                    .FirstOrDefaultAsync(v => v.Id == id, cancellationToken: ctn),
            options: new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(30),
                LocalCacheExpiration = TimeSpan.FromMinutes(25),
            },
            cancellationToken: ct
        );

        if (vCodeCache is null || vCodeCache.OtpType != otpType || vCodeCache.IsExpired)
            return null;

        // compare hash
        var isValidHash = cryptographyService.IsvalidOtp(userSubmittedOtp, vCodeCache.HashedValue);

        if (isValidHash)
            return vCodeCache;

        logger.LogError("Invalid hash for {hash}", vCodeCache.HashedValue);
        return null;
    }

    private async Task DeleteVerificationCode(Guid id, CancellationToken cancellationToken)
    {
        await Task.WhenAll(
            hybridCache.RemoveAsync(CacheKeys.VerificationCode(id), cancellationToken).AsTask(),
            context.VerificationCodes.Where(v => v.Id == id).ExecuteDeleteAsync(cancellationToken)
        );
    }
}
