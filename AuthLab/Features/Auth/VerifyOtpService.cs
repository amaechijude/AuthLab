using AuthLab.Data;
using AuthLab.Entities;
using AuthLab.Features.ApiResponseFactory;
using AuthLab.Features.Cache;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace AuthLab.Features.Auth;

public sealed record ConfirmEmailRequest(string Otp, Guid Id);

public sealed record ResetPasswordRequest(
    Guid Id,
    string Otp,
    string Password,
    string ConfirmPassword
);

public sealed record ResetPassowrdResponse(string Message);

public class ResetPassowrdValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPassowrdValidator()
    {
        RuleFor(r => r.Id).NotNull();

        RuleFor(r => r.Otp).NotEmpty().MinimumLength(6);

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
    IPasswordHasher<User> passwordHasher,
    AppDbContext context,
    IValidator<ResetPasswordRequest> validator
)
{
    public async Task<ApiResponse<ResetPassowrdResponse>> ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken ct
    )
    {
        var validationResult = await validator.ValidateAsync(request, cancellation: ct);
        if (!validationResult.IsValid)
            return ApiResponse<ResetPassowrdResponse>.Validation(validationResult.Errors);

        var vCode = await GetVerificationCodeFromCacheAsync(request.Id, request.Otp.Trim(), ct);

        if (vCode is null || vCode.OtpType != OtpType.ResetPassword || vCode.IsExpired)
        {
            return ApiResponse<ResetPassowrdResponse>.BadRequest("Expired or invalid Otp");
        }

        var user = await context.Users.FindAsync([vCode.Id], cancellationToken: ct);

        if (user is null)
        {
            return ApiResponse<ResetPassowrdResponse>.BadRequest("Expired or invalid Otp");
        }

        var newHashedPassword = passwordHasher.HashPassword(user, request.Password);

        user.AddPasswordHash(newHashedPassword);
        await context.SaveChangesAsync(ct);

        await DeleteVerificationCode(vCode.Id, ct);

        return ApiResponse<ResetPassowrdResponse>.Success(
            new ResetPassowrdResponse("Password Reset successfull")
        );
    }

    public async Task<ApiResponse<RegisterResponse>> ConfirmEmailAsync(
        ConfirmEmailRequest request,
        CancellationToken ct
    )
    {
        var otp = request.Otp.Trim();

        if (string.IsNullOrWhiteSpace(otp) || otp.Length != 6)
            return ApiResponse<RegisterResponse>.BadRequest("Invalid Otp");

        if (request.Id == Guid.Empty)
            return ApiResponse<RegisterResponse>.BadRequest("Session Expired");

        var vCode = await GetVerificationCodeFromCacheAsync(request.Id, otp, ct);
        if (vCode is null || vCode.OtpType != OtpType.Registration || vCode.IsExpired)
        {
            return ApiResponse<RegisterResponse>.BadRequest("Expired or invalid Otp");
        }

        var user = await context.Users.FindAsync([vCode.Id], cancellationToken: ct);
        if (user is null)
        {
            return ApiResponse<RegisterResponse>.BadRequest("Expired or invalid Otp");
        }
        user.MarkEmailConfirmed();

        await DeleteVerificationCode(vCode.Id, ct);

        await context.SaveChangesAsync(ct);

        return ApiResponse<RegisterResponse>.Success(
            new RegisterResponse("Email confirmed, you can now login")
        );
    }

    private async Task<VerificationCode?> GetVerificationCodeFromCacheAsync(
        Guid id,
        string value,
        CancellationToken cancellationToken
    )
    {
        var cacheKey = CacheKeys.VerificationCode(id);

        return await hybridCache.GetOrCreateAsync(
            key: cacheKey,
            factory: async ct =>
                await context
                    .VerificationCodes.AsNoTracking()
                    .Where(v => v.Id == id && v.Value == value)
                    .FirstOrDefaultAsync(ct),
            options: new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(30),
                LocalCacheExpiration = TimeSpan.FromMinutes(25),
            },
            cancellationToken: cancellationToken
        );
    }

    private async Task DeleteVerificationCode(Guid id, CancellationToken cancellationToken)
    {
        await Task.WhenAll(
            [
                hybridCache.RemoveAsync(CacheKeys.VerificationCode(id), cancellationToken).AsTask(),
                context
                    .VerificationCodes.Where(v => v.Id == id)
                    .ExecuteDeleteAsync(cancellationToken),
            ]
        );
    }
}
