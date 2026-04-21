using AuthLab.Common.Data;
using AuthLab.Common.Entities;
using AuthLab.Features.ApiResponseFactory;
using AuthLab.Features.Auth.Interface;
using AuthLab.Features.Cache;
using AuthLab.Features.Email;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace AuthLab.Features.Auth;

public sealed record RegisterRequest(
    string Email,
    string FirstName,
    string Password,
    string? ConfirmPassword
);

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

        RuleFor(r => r.FirstName).NotEmpty().MinimumLength(2);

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

public sealed partial class OnboardService(
    HybridCache hybridCache,
    CryptographyService cryptographyService,
    IPasswordHasher<User> passwordHasher,
    AppDbContext context,
    EnqueOtpEmailService enqueOtpEmail,
    ILogger<OnboardService> logger
) : IOnboardService
{
    public async Task<ApiResponse<RegisterResponse>> RegisterUserAsync(
        RegisterRequest request,
        CancellationToken ct
    )
    {
        var registerValidator = new RegisterRequestValidator();

        var validationResult = await registerValidator.ValidateAsync(request, cancellation: ct);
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

        var role = await context
            .Roles.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Name == CustomAppRoles.Customer, cancellationToken: ct);

        var user = User.Create(request.Email);
        var hashedpassword = passwordHasher.HashPassword(user, request.Password);
        user.AddPasswordHash(hashedpassword);
        context.Users.Add(user);

        if (role is not null)
            user.Roles.Add(role);

        var (otpId, plainOtp) = await GenerateAndAddOtpToDbAndCache(
            user.Id,
            OtpType.Registration,
            user.Email,
            ct
        );

        await context.SaveChangesAsync(ct);

        // dispatch otp
        await DispatchOtp(
            subject: "Registration Verificat",
            plainOtp: plainOtp,
            email: user.Email,
            ct
        );
        return ApiResponse<RegisterResponse>.Success(
            new RegisterResponse(
                "Registration successful, check your email for the confirmation code",
                otpId
            )
        );
    }

    private async Task<(Guid otpid, string plainOtp)> GenerateAndAddOtpToDbAndCache(
        Guid userid,
        OtpType otpType,
        string userEmail,
        CancellationToken ct
    )
    {
        var (plainOtp, hashedOtp) = cryptographyService.GenerateOtp();

        var otpCode = OtpCode.Create(userid, hashedOtp, otpType, userEmail);
        context.OtpCodes.Add(otpCode);

        var cachekey = CacheKeys.OtpCode(otpCode.Id);
        var cachedOtp = new OtpCodeDto(
            otpCode.Id,
            otpCode.HashedValue,
            otpCode.UserId,
            otpCode.GeneratedOn,
            otpCode.ExpiresOn,
            otpCode.OtpType,
            otpCode.RetryAttempt,
            otpCode.UserEmail
        );
        await hybridCache.SetAsync(
            cachekey,
            cachedOtp,
            cancellationToken: ct,
            options: new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(30),
                LocalCacheExpiration = TimeSpan.FromMinutes(20),
            }
        );

        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation(
                "Code created on {GeneratedOn}, expires on {ExpiresOn}, expires in {RemainingMinutes} minutes",
                otpCode.GeneratedOn,
                otpCode.ExpiresOn,
                cachedOtp.RemainingMinutes
            );

        return (otpCode.Id, plainOtp);
    }

    private async Task DispatchOtp(
        string subject,
        string plainOtp,
        string email,
        CancellationToken cancellationToken
    )
    {
        // dispatch otp
        var request = new EmailOtpRequest(email, plainOtp, email, subject);
        await enqueOtpEmail.EnqueMail(request, cancellationToken);
    }
}
