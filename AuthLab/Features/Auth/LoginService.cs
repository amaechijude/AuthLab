using AuthLab.Data;
using AuthLab.Entities;
using AuthLab.Features.ApiResponseFactory;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AuthLab.Features.Auth;

public sealed record LoginResponse(string AccesToken, string RefreshToken);

public sealed record LoginRequest(string Email, string Password);

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(l => l.Email).NotEmpty().EmailAddress();

        RuleFor(l => l.Password).NotEmpty().MinimumLength(6);
    }
}

public class LoginService(
    IPasswordHasher<User> passwordHasher,
    AppDbContext context,
    TokenGenerator tokenGenerator,
    IValidator<LoginRequest> validator
)
{
    public async Task<ApiResponse<LoginResponse>> LoginAsync(
        LoginRequest request,
        CancellationToken ct
    )
    {
        var validationResult = await validator.ValidateAsync(request, cancellation: ct);
        if (!validationResult.IsValid)
        {
            var erroes = validationResult.Errors;
            return ApiResponse<LoginResponse>.Validation(validationResult.Errors);
        }

        var user = await context
            .Users.AsNoTracking()
            .Include(u => u.Roles)
            .FirstOrDefaultAsync(u => u.Email == request.Email, cancellationToken: ct);

        if (user is null)
            return ApiResponse<LoginResponse>.BadRequest("Invalid Credentials");

        if (!user.EmailConfirmed)
            return ApiResponse<LoginResponse>.BadRequest("EMail not comfirmed");

        var verifyPassword = passwordHasher.VerifyHashedPassword(
            user: user,
            hashedPassword: user.PasswordHash,
            providedPassword: request.Password
        );

        if (verifyPassword == PasswordVerificationResult.Failed)
            return ApiResponse<LoginResponse>.BadRequest("Invalid Credentials");

        var refreshToken = RefreshToken.Create(user.Id);
        context.RefreshTokens.Add(refreshToken);

        var roles = user.Roles.Select(r => r.Name).ToList();
        var accessToken = tokenGenerator.GenerateToken(user, roles);

        await context.SaveChangesAsync(ct);

        return ApiResponse<LoginResponse>.Success(
            new LoginResponse(accessToken, refreshToken.Value)
        );
    }
}
