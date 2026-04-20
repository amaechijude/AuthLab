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
        // validate
        if (string.IsNullOrWhiteSpace(request.Jwt) || request.Jwt.Length < 20)
            return ApiResponse<LoginResponse>.BadRequest("Invalid request");

        var payload = await ValidateClientsGoogleJwtToken(
            request.Jwt,
            googleOptions.Value.ClientId
        );
        if (payload is null)
            return ApiResponse<LoginResponse>.BadRequest("Invalid or expired seesion");

        // fetch oauth plus user
        var oauthaccount = await context
            .OauthAccounts.AsNoTracking()
            .Include(a => a.User)
            .FirstOrDefaultAsync(
                a => a.Provider == OauthProvider.Google && a.ProviderUserSubject == payload.Subject,
                cancellationToken
            );
        
        if ()
    }

    private async Task<GoogleJsonWebSignature.Payload?> ValidateClientsGoogleJwtToken(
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
            logger.LogError(ex, "Google jwt validation failed. {message}", ex.Message);
            return null;
        }
    }
}

public sealed class GoogleSettings
{
    [Required, MinLength(15)]
    public string ClientId { get; set; } = string.Empty;
}
