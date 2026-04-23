using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text;
using AuthLab.Common.Data;
using AuthLab.Common.Exceptions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AuthLab.Features.Auth;

public sealed record TokenGeneratorRequest(Guid UserId, List<string> Roles);

public sealed class TokenGenerator(IOptions<JwtOptions> options)
{
    private readonly JwtOptions _options = options.Value;

    public string GenerateToken(TokenGeneratorRequest request)
    {
        if (request.Roles.Count == 0)
            request.Roles.Add(CustomAppRoles.Customer);

        var claims = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, request.UserId.ToString()),
                .. request.Roles.Select(role => new Claim(ClaimTypes.Role, role)),
            ]
        );
        // Add roles
        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SecretKey));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            IssuedAt = DateTime.UtcNow,
            Expires = DateTime.UtcNow.AddMinutes(15),
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            SigningCredentials = credentials,
        };

        JsonWebTokenHandler handler = new();
        var accessToken = handler.CreateToken(tokenDescriptor);

        return accessToken;
    }
}

public class JwtOptions
{
    [Required, MinLength(50, ErrorMessage = $"JWT {nameof(SecretKey)} is missing or invalid")]
    public string SecretKey { get; set; } = string.Empty;

    [Required, MinLength(5, ErrorMessage = $"JWT {nameof(Issuer)} is missing or invalid")]
    public string Issuer { get; set; } = string.Empty;

    [Required, MinLength(5, ErrorMessage = $"JWT {nameof(Audience)} is missing or invalid")]
    public string Audience { get; set; } = string.Empty;
}

public sealed class EmailNotVerifiedException(string message)
    : AppExceptions(message, System.Net.HttpStatusCode.BadRequest);
