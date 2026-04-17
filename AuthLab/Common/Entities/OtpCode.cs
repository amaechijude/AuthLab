namespace AuthLab.Common.Entities;

public sealed class OtpCode
{
    public Guid Id { get; private init; }
    public string HashedValue { get; private set; } = string.Empty;
    public Guid UserId { get; private init; }
    public DateTimeOffset RefreshedOn { get; private init; }
    public DateTimeOffset ExpiresOn { get; private init; }
    public OtpType OtpType { get; private init; }
    public bool IsExpired => DateTimeOffset.UtcNow > ExpiresOn;
    public int RemainingMinutes => (int)(ExpiresOn - DateTimeOffset.UtcNow).TotalMinutes;

    public static OtpCode Create(Guid userid, string hashedOtp, OtpType otpType, int expiryInMinutes = 30)
    {
        var utc = DateTimeOffset.UtcNow;
        return new OtpCode
        {
            Id = Guid.CreateVersion7(),
            HashedValue = hashedOtp,
            UserId = userid,
            RefreshedOn = utc,
            OtpType = otpType,
            ExpiresOn = utc.AddMinutes(expiryInMinutes + 1)
        };
    }
}
