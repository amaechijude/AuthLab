namespace AuthLab.Common.Entities;

public class RefreshToken
{
    public Guid Id { get; private set; }
    public string Value { get; private init; } = string.Empty;
    public bool IsBlacklisted { get; private set; } = false;

    public Guid UserId { get; private init; }
    public User? User { get; private set; }

    public static RefreshToken Create(Guid userId)
    {
        return new RefreshToken
        {
            Id = Guid.CreateVersion7(),
            IsBlacklisted = false,
            Value = GenerateRefreshToken(),

            UserId = userId,
        };
    }

    private static string GenerateRefreshToken()
    {
        var randomBytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
        return Convert.ToHexString(randomBytes);
    }
}
