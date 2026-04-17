using AuthLab.Common.Data;
using AuthLab.Common.Entities;
using AuthLab.Entities;
using AuthLab.Features.ApiResponseFactory;
using AuthLab.Features.Cache;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace AuthLab.Features.Auth;

public sealed record RegisterRequest(string Email, string Password, string? ConfirmPassword);

public sealed record RegisterResponse(string Message, Guid OtpId);

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(r => r.Email)
            .NotEmpty()
            .WithMessage("Email field must not be empty")
            .EmailAddress()
            .WithMessage("must be a valid email");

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

public sealed class RegisterService(
    HybridCache hybridCache,
    IPasswordHasher<User> passwordHasher,
    AppDbContext context,
    IValidator<RegisterRequest> validator,
    ILogger<RegisterService> logger
)
{
    public async Task<ApiResponse<RegisterResponse>> RegisterUserAsync(
        RegisterRequest request,
        CancellationToken ct
    )
    {
        var validationResult = await validator.ValidateAsync(request, cancellation: ct);
        if (!validationResult.IsValid)
        {
            return ApiResponse<RegisterResponse>.Validation(validationResult.Errors);
        }
        var exixtingUser = await context.Users.AnyAsync(
            u => u.Email == request.Email,
            cancellationToken: ct
        );
        if (exixtingUser)
        {
            return ApiResponse<RegisterResponse>.BadRequest(
                "Possible Duplicate request Check yor email for confirmation message"
            );
        }

        var user = User.Create(request.Email);
        var hashedpassword = passwordHasher.HashPassword(user, request.Password);
        user.AddPasswordHash(hashedpassword);
        context.Users.Add(user);

        var vCode = VerificationCode.Create(user.Id, OtpType.Registration);
        context.VerificationCodes.Add(vCode);

        await context.SaveChangesAsync(ct);

        // dispatch otp
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Your verification code is {code}", vCode.Value);

        return ApiResponse<RegisterResponse>.Success(
            new RegisterResponse(
                "Registration successful, check your email for the confirmation code",
                vCode.Id
            )
        );
    }

    private async Task AddOtpCodeToCache(VerificationCode otpCode, CancellationToken ct)
    {
        var cachekey = CacheKeys.VerificationCode(otpCode.Id);
        await hybridCache.SetAsync(
            cachekey,
            otpCode,
            cancellationToken: ct,
            options: new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(30),
                LocalCacheExpiration = TimeSpan.FromMinutes(20),
            }
        );
    }
}
