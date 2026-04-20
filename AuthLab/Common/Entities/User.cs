namespace AuthLab.Common.Entities;

public sealed class User
{
    public Guid Id { get; private init; }
    public string Email { get; private init; } = string.Empty;
    public string NormalizedEmail { get; private init; } = string.Empty;
    public bool EmailConfirmed { get; private set; }
    public string PasswordHash { get; private set; } = string.Empty;
    public DateTimeOffset LastPasswordChange { get; private set; }
    public DateTimeOffset CreatedAt { get; private init; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public ICollection<Role> Roles { get; set; } = [];
    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];
    public ICollection<OauthAccount> OauthAccounts { get; set; } = [];

    public static User Create(string email)
    {
        return new User
        {
            Id = Guid.CreateVersion7(),
            Email = email,
            NormalizedEmail = email.ToLowerInvariant().Trim(),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            LastPasswordChange = DateTimeOffset.UtcNow,
        };
    }

    public void AddPasswordHash(string passwordHash)
    {
        PasswordHash = passwordHash;
        LastPasswordChange = DateTimeOffset.UtcNow;
    }

    public void MarkEmailConfirmed()
    {
        EmailConfirmed = true;
    }
}
