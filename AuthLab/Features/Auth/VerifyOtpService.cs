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

public sealed record OtpCodeDto(
    Guid Id,
    string HashedValue,
    Guid UserId,
    DateTimeOffset GeneratedOn,
    DateTimeOffset ExpiresOn,
    OtpType OtpType,
    int RetryAttempt,
    string UserEmail
)
{
    public bool IsExpired => ExpiresOn < DateTimeOffset.UtcNow;

    public bool HasCooleedDown => DateTimeOffset.UtcNow > GeneratedOn.AddMinutes(3);
    public int RetryInSeconds =>
        Math.Max(0, (int)(GeneratedOn.AddMinutes(3) - DateTimeOffset.UtcNow).TotalSeconds);

    public int RemainingMinutes =>
        Math.Max(0, (int)(ExpiresOn - DateTimeOffset.UtcNow).TotalMinutes);
};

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
            return ApiResponse<VerifyOtpResponse>.BadRequest("Expired or invalid");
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
            return ApiResponse<VerifyOtpResponse>.BadRequest("Expired or invalid Otp");

        var user = await context.Users.FindAsync([vCode.UserId], cancellationToken: ct);
        if (user is null)
            return ApiResponse<VerifyOtpResponse>.BadRequest("User does not exist");

        user.MarkEmailConfirmed();

        await DeleteVerificationCode(vCode.Id, ct);

        await context.SaveChangesAsync(ct);

        return ApiResponse<VerifyOtpResponse>.Success(
            new VerifyOtpResponse("Email confirmed, you can now login")
        );
    }

    private async Task<OtpCodeDto?> GetAndValidateOtpCode(
        string otpId,
        OtpType otpType,
        string userSubmittedOtp,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(otpId) || !Guid.TryParse(otpId, out var id))
            return null;

        var cacheKey = CacheKeys.OtpCode(id);

        var cached = await hybridCache.GetOrCreateAsync<OtpCodeDto?>(
            key: cacheKey,
            factory: async ctn => await GetOtpFactory(id, ctn),
            options: new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(30),
                LocalCacheExpiration = TimeSpan.FromMinutes(25),
            },
            cancellationToken: ct
        );

        if (cached is null)
        {
            logger.LogWarning("OTP {OtpId} not found or already expired", id);
            return null;
        }

        // guard against cache serving a code that expired while sitting in cache
        if (cached.IsExpired)
        {
            logger.LogWarning("OTP {OtpId} expired at {ExpiresOn}", id, cached.ExpiresOn);
            await DeleteVerificationCode(cached.Id, ct); // evict stale entry
            return null;
        }

        if (cached.OtpType != otpType)
        {
            logger.LogWarning(
                "OTP {OtpId} type mismatch: expected {Expected}, got {Actual}",
                id,
                otpType,
                cached.OtpType
            );
            return null;
        }

        var isValid = cryptographyService.IsvalidOtp(userSubmittedOtp, cached.HashedValue);
        if (isValid)
            return cached;
        logger.LogWarning("OTP {OtpId} hash mismatch", id);
        return null;
    }

    private async Task<OtpCodeDto?> GetOtpFactory(Guid id, CancellationToken ct)
    {
        return await context
            .OtpCodes.AsNoTracking()
            .Where(o => o.Id == id)
            .Select(s => new OtpCodeDto(
                s.Id,
                s.HashedValue,
                s.UserId,
                s.GeneratedOn,
                s.ExpiresOn,
                s.OtpType,
                s.RetryAttempt,
                s.UserEmail
            ))
            .FirstOrDefaultAsync(cancellationToken: ct);
    }

    private async Task DeleteVerificationCode(Guid id, CancellationToken cancellationToken)
    {
        await Task.WhenAll(
            hybridCache.RemoveAsync(CacheKeys.OtpCode(id), cancellationToken).AsTask(),
            context.OtpCodes.Where(v => v.Id == id).ExecuteDeleteAsync(cancellationToken)
        );
    }
}
