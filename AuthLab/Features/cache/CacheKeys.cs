namespace AuthLab.Features.Cache;

public static class CacheKeys
{
    public static string OtpCode(Guid id) => $"Otp-{id}";
}
