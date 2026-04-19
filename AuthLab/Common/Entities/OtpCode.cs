namespace AuthLab.Common.Entities;

public sealed class OtpCode
{
    public Guid Id { get; private init; }
    public string HashedValue { get; private set; } = string.Empty;
    public Guid UserId { get; private init; }
    public DateTimeOffset GeneratedOn { get; private set; }
    public DateTimeOffset ExpiresOn { get; private set; }
    public OtpType OtpType { get; private init; }
    public int RetryAttempt { get; set; } = 1;
    public string UserEmail { get; private init; } = string.Empty;

    public static OtpCode Create(
        Guid userId,
        string hashedOtp,
        OtpType otpType,
        string userEmail,
        int expiryInMinutes = 30
    )
    {
        return new OtpCode
        {
            Id = Guid.CreateVersion7(),
            HashedValue = hashedOtp,
            UserId = userId,
            GeneratedOn = DateTimeOffset.UtcNow,
            OtpType = otpType,
            ExpiresOn = DateTimeOffset.UtcNow.AddMinutes(expiryInMinutes),
            UserEmail = userEmail,
        };
    }
}
