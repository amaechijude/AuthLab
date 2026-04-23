using System.ComponentModel.DataAnnotations;
using AuthLab.Common.Data;
using AuthLab.Common.Entities;
using AuthLab.Features.ApiResponseFactory;
using Google.Apis.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AuthLab.Features.Auth;

public sealed record GoogleLoginRequest(string Jwt);

public sealed class GoogleLoginService(
    IOptions<GoogleSettings> googleOptions,
    AppDbContext context,
    TokenGenerator tokenGenerator,
    ILogger<GoogleLoginService> logger
)
{
    public async Task<ApiResponse<LoginResponse>> GoogleLoginAsync(
        GoogleLoginRequest request,
        CancellationToken cancellationToken
    )
    {
        // Basic format guard — real validation is done by Google's library
        if (string.IsNullOrWhiteSpace(request.Jwt) || request.Jwt.Count(c => c == '.') != 2)
            return ApiResponse<LoginResponse>.BadRequest("Invalid request");

        var payload = await ValidateGoogleJwtAsync(request.Jwt, googleOptions.Value.ClientId);
        if (payload is null)
            return ApiResponse<LoginResponse>.BadRequest("Invalid or expired session");

        // Google accounts whose email isn't verified should not be trusted
        if (!payload.EmailVerified)
            return ApiResponse<LoginResponse>.BadRequest("Google account email is not verified");

        var user = await ResolveUserAsync(payload, cancellationToken);

        var refreshToken = RefreshToken.Create(user.Id);
        context.RefreshTokens.Add(refreshToken);

        // Materialize roles before SaveChangesAsync to avoid deferred-enumeration issues
        var roles = user.Roles.Select(r => r.Name).ToList();
        var accessToken = tokenGenerator.GenerateToken(new TokenGeneratorRequest(user.Id, roles));

        await context.SaveChangesAsync(cancellationToken);

        return ApiResponse<LoginResponse>.Success(
            new LoginResponse(accessToken, refreshToken.Value)
        );
    }

    private async Task<User> ResolveUserAsync(
        GoogleJsonWebSignature.Payload payload,
        CancellationToken cancellationToken
    )
    {
        var existingUser = await context
            .Users.Include(u => u.Roles)
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email == payload.Email, cancellationToken);

        if (existingUser is not null)
            return existingUser;

        // Brand new user
        var newUser = User.Create(payload);
        context.Users.Add(newUser);

        return newUser;
    }

    private async Task<GoogleJsonWebSignature.Payload?> ValidateGoogleJwtAsync(
        string jwt,
        string clientId
    )
    {
        try
        {
            var settings = new GoogleJsonWebSignature.ValidationSettings
            {
                Audience = [clientId],
                IssuedAtClockTolerance = TimeSpan.FromSeconds(60),
            };
            return await GoogleJsonWebSignature.ValidateAsync(jwt, settings);
        }
        catch (InvalidJwtException ex)
        {
            logger.LogWarning(ex, "Google JWT validation failed: {Message}", ex.Message);
            return null;
        }
    }
}

public sealed class GoogleSettings
{
    [Required, MinLength(15)]
    public string ClientId { get; set; } = string.Empty;
}
