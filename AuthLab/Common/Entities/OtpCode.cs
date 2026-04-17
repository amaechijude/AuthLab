namespace AuthLab.Common.Entities;

public sealed class OtpCode
{
    public Guid Id { get; private init; }
    public string HashedValue { get; private set; } = string.Empty;
    public Guid UserId { get; private init; }
    public DateTimeOffset CreatedOn { get; private init; }
    public DateTimeOffset ExpiresOn { get; private init; }
    public OtpType OtpType { get; private init; }

    public static OtpCode Create(
        Guid userId,
        string hashedOtp,
        OtpType otpType,
        int expiryInMinutes = 30
    )
    {
        return new OtpCode
        {
            Id = Guid.CreateVersion7(),
            HashedValue = hashedOtp,
            UserId = userId,
            CreatedOn = DateTimeOffset.UtcNow,
            OtpType = otpType,
            ExpiresOn = DateTimeOffset.UtcNow.AddMinutes(expiryInMinutes),
        };
    }

    public static implicit operator OtpCode(ValueTask<OtpCode> v)
    {
        throw new NotImplementedException();
    }
}
