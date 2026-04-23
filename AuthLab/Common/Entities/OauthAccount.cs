//namespace AuthLab.Common.Entities;

//public class OauthAccount
//{
//    public Guid Id { get; private init; }

//    public Guid UserId { get; private init; }
//    public User User { get; private set; } = null!;
//    public OauthProvider Provider { get; private init; }
//    public string ProviderUserSubject { get; private init; } = string.Empty;
//    public DateTimeOffset CreatedAt { get; private init; }

//    public static OauthAccount Create(
//        Guid userId,
//        OauthProvider provider,
//        string providerUserSubject
//    )
//    {
//        return new OauthAccount
//        {
//            Id = Guid.CreateVersion7(),
//            UserId = userId,
//            Provider = provider,
//            ProviderUserSubject = providerUserSubject,
//            CreatedAt = DateTimeOffset.UtcNow,
//        };
//    }
//}
