namespace AuthLab.Features.Cache;

public static class CacheKeys
{
    public static string VerificationCode(Guid Id) => $"Otp-{Id}";
}
