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

        var (user, isNewUser) = await ResolveUserAsync(payload, cancellationToken);

        // Only fire MarkEmailConfirmed once, on account creation
        if (isNewUser)
            user.MarkEmailConfirmed();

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

    /// <summary>
    /// Resolves the application user for the given Google payload using this precedence:
    ///   1. Existing OAuth account → return its user (already linked).
    ///   2. Existing user by email → link a new OAuth account to them (account merging).
    ///   3. Neither → create a brand-new user and OAuth account.
    /// Returns the user and a flag indicating whether the user was just created.
    /// </summary>
    private async Task<(User user, bool isNewUser)> ResolveUserAsync(
        GoogleJsonWebSignature.Payload payload,
        CancellationToken cancellationToken
    )
    {
        // --- 1. Happy path: OAuth account already exists ---
        var existingOauthAccount = await context
            .OauthAccounts.Include(a => a.User)
            .ThenInclude(u => u.Roles)
            .FirstOrDefaultAsync(
                a => a.Provider == OauthProvider.Google && a.ProviderUserSubject == payload.Subject,
                cancellationToken
            );

        if (existingOauthAccount is not null)
            return (existingOauthAccount.User, isNewUser: false);

        // --- 2. No OAuth account, but a user with this email already exists ---
        //        Link the Google account to them rather than creating a duplicate.
        var existingUser = await context
            .Users.Include(u => u.Roles)
            .FirstOrDefaultAsync(u => u.Email == payload.Email, cancellationToken);

        if (existingUser is not null)
        {
            var linkedAccount = OauthAccount.Create(
                existingUser.Id,
                OauthProvider.Google,
                payload.Subject
            );
            context.OauthAccounts.Add(linkedAccount);

            if (logger.IsEnabled(LogLevel.Information))
                logger.LogInformation(
                    "Linked Google account (subject {Subject}) to existing user {UserId}",
                    payload.Subject,
                    existingUser.Id
                );

            return (existingUser, isNewUser: false);
        }

        // --- 3. Brand new user ---
        var newUser = User.Create(payload.Email);
        context.Users.Add(newUser);

        var customerRole = await context.Roles.FirstOrDefaultAsync(
            r => r.Name == CustomAppRoles.Customer,
            cancellationToken
        );

        if (customerRole is null)
        {
            // The Customer role is a required seed — missing it is a configuration error.
            logger.LogError(
                "Required role '{Role}' was not found in the database. "
                    + "The new user {UserId} will have no roles.",
                CustomAppRoles.Customer,
                newUser.Id
            );
        }
        else
        {
            newUser.Roles.Add(customerRole);
        }

        var newOauthAccount = OauthAccount.Create(
            newUser.Id,
            OauthProvider.Google,
            payload.Subject
        );
        context.OauthAccounts.Add(newOauthAccount);

        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation(
                "Created new user {UserId} via Google OAuth (subject {Subject})",
                newUser.Id,
                payload.Subject
            );

        return (newUser, isNewUser: true);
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
