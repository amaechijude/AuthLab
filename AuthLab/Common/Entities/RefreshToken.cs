namespace AuthLab.Common.Entities;

public class RefreshToken
{
    public Guid Id { get; private set; }
    public string Value { get; private init; } = string.Empty;

    public Guid UserId { get; private init; }
    public User User { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private init; }
    public DateTimeOffset ExpiresOn { get; private init; }
    public bool IsExpired => DateTimeOffset.UtcNow > ExpiresOn;

    public static RefreshToken Create(Guid userId, int daysToExpiry = 7)
    {
        return new RefreshToken
        {
            Id = Guid.CreateVersion7(),
            Value = GenerateRefreshToken(),

            UserId = userId,
            CreatedAt = DateTimeOffset.UtcNow,
            ExpiresOn = DateTimeOffset.UtcNow.AddDays(daysToExpiry),
        };
    }

    private static string GenerateRefreshToken()
    {
        var randomBytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
        return Convert.ToHexString(randomBytes);
    }
}
