using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace AuthLab.Features.Auth;

public sealed class CryptographyService(IOptions<PiiSecurityOptions> options)
{
    private readonly byte[] _secretKey = Encoding.UTF8.GetBytes(options.Value.HashingKey);

    public (string plainOtp, string hashedOtp) GenerateOtp()
    {
        var otp = GenerateRandomOtp();

        return (otp, HashOtp(otp));
    }

    public bool IsvalidOtp(string userInput, string hashedOtp)
    {
        var hashedInput = HashOtp(userInput);

        return CryptographicOperations.FixedTimeEquals(
            Convert.FromBase64String(hashedOtp),
            Convert.FromBase64String(hashedInput)
        );
    }

    private static string GenerateRandomOtp() =>
        RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");

    private string HashOtp(string input)
    {
        using var hmac = new HMACSHA256(_secretKey);
        var hashBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(input));

        return Convert.ToBase64String(hashBytes);
    }
}

public sealed class PiiSecurityOptions
{
    [Required, MinLength(64)]
    public string HashingKey { get; set; } = string.Empty;
}
