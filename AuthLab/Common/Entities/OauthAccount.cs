namespace AuthLab.Common.Entities;

public class OauthAccount(Guid userId)
{
    public Guid Id { get; set; }

    public Guid UserId { get; private set; } = userId;
    public User User { get; set; } = null!;
    public OauthProvider Provider { get; set; }
    public string ProviderUserSubject { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
