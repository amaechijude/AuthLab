using System.Security.Cryptography;

namespace AuthLab.Entities;

public sealed class VerificationCode
{
    public Guid Id { get; private init; }
    public string Value { get; private set; } = string.Empty;
    public Guid UserId { get; private init; }
    public DateTimeOffset RefreshedOn { get; private init; }
    public DateTimeOffset ExpiresOn { get; private init; }
    public OtpType OtpType { get; private init; }
    public bool IsExpired => DateTimeOffset.UtcNow > ExpiresOn;

    public static VerificationCode Create(Guid userid, OtpType otpType)
    {
        var utc = DateTimeOffset.UtcNow;
        return new VerificationCode
        {
            Id = Guid.CreateVersion7(),
            Value = GenerateRandomOtp(),
            UserId = userid,
            RefreshedOn = utc,
            ExpiresOn = utc.AddMinutes(30),
            OtpType = otpType,
        };
    }

    private static string GenerateRandomOtp() =>
        RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");
}
