namespace AuthLab.Features.Cache;

public static class CacheKeys
{
    public static string VerificationCode(Guid id) => $"Otp-{id}";
}
