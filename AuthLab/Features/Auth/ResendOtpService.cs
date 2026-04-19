using AuthLab.Common.Data;
using AuthLab.Features.ApiResponseFactory;
using AuthLab.Features.Cache;
using AuthLab.Features.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace AuthLab.Features.Auth;

public sealed record ResendOtpRequest(string OtpId);

public sealed record ResendOtpResponse(string Message, Guid OtpId);

public sealed class ResendOtpService(
    AppDbContext context,
    HybridCache hybridCache,
    CryptographyService cryptographyService,
    EnqueOtpEmailService enqueOtpEmailService
)
{
    private const int MAX_RETRY_COUNT = 5;

    public async Task<ApiResponse<ResendOtpResponse>> HandleAsync(
        ResendOtpRequest request,
        CancellationToken cancellationToken
    )
    {
        if (!Guid.TryParse(request.OtpId, out var otpId))
            return ApiResponse<ResendOtpResponse>.BadRequest("Invalid request Id");

        var otpCode = await hybridCache.GetOrCreateAsync(
            key: CacheKeys.OtpCode(otpId),
            factory: async ct => await GetOtpFactory(otpId, ct),
            options: new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(30),
                LocalCacheExpiration = TimeSpan.FromMinutes(25),
            },
            cancellationToken: cancellationToken
        );
        if (otpCode is null)
            return ApiResponse<ResendOtpResponse>.BadRequest("Invalid or Expired Session");

        if (otpCode.RetryAttempt >= MAX_RETRY_COUNT)
        {
            await FlushOtpCodeFromCacheAndDb(otpId, cancellationToken);
            return ApiResponse<ResendOtpResponse>.BadRequest(
                "Max retry Attempts Reached. Start Afresh"
            );
        }

        //var coolDown
        if (!otpCode.HasCooleedDown)
            return ApiResponse<ResendOtpResponse>.TooManyRequest(
                $"Retry again in {otpCode.RetryInSeconds} seconds. {MAX_RETRY_COUNT - otpCode.RetryAttempt} Attempts remaining"
            );

        // generate new one
        var plainOtp = await UpdateAndAddOtpToDbAndCacheAsync(otpCode, cancellationToken);

        // dispatch email
        await DispatchOtpAsync(plainOtp, otpCode.UserEmail, cancellationToken);
        return ApiResponse<ResendOtpResponse>.Success(
            new ResendOtpResponse("Otp resent successfully", otpCode.Id)
        );
    }

    private async Task<OtpCodeDto?> GetOtpFactory(Guid id, CancellationToken ct)
    {
        return await context
            .OtpCodes.AsNoTracking()
            .Where(o => o.Id == id)
            .Select(s => new OtpCodeDto(
                s.Id,
                s.HashedValue,
                s.UserId,
                s.GeneratedOn,
                s.ExpiresOn,
                s.OtpType,
                s.RetryAttempt,
                s.UserEmail
            ))
            .FirstOrDefaultAsync(cancellationToken: ct);
    }

    private async Task FlushOtpCodeFromCacheAndDb(Guid id, CancellationToken cancellationToken)
    {
        await Task.WhenAll(
            hybridCache.RemoveAsync(CacheKeys.OtpCode(id), cancellationToken).AsTask(),
            context.OtpCodes.Where(v => v.Id == id).ExecuteDeleteAsync(cancellationToken)
        );
    }

    private async Task DispatchOtpAsync(
        string plainOtp,
        string email,
        CancellationToken cancellationToken
    )
    {
        // dispatch otp
        var request = new EmailOtpRequest(email, plainOtp, email, "Verify Otp");
        await enqueOtpEmailService.EnqueMail(request, cancellationToken);
    }

    private async Task<string> UpdateAndAddOtpToDbAndCacheAsync(
        OtpCodeDto otpCode,
        CancellationToken ct
    )
    {
        var (plainOtp, hashedOtp) = cryptographyService.GenerateOtp();
        var utc = DateTimeOffset.UtcNow;
        var attempt = otpCode.RetryAttempt;

        await context
            .OtpCodes.Where(o => o.Id == otpCode.Id)
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(u => u.HashedValue, hashedOtp)
                        .SetProperty(u => u.RetryAttempt, attempt += 1)
                        .SetProperty(u => u.GeneratedOn, utc)
                        .SetProperty(u => u.ExpiresOn, utc.AddMinutes(30)),
                cancellationToken: ct
            );

        var cachekey = CacheKeys.OtpCode(otpCode.Id);
        var cachedOtp = new OtpCodeDto(
            otpCode.Id,
            hashedOtp,
            otpCode.UserId,
            utc,
            utc.AddMinutes(30),
            otpCode.OtpType,
            attempt += 1,
            otpCode.UserEmail
        );
        await hybridCache.SetAsync(
            cachekey,
            cachedOtp,
            cancellationToken: ct,
            options: new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(30),
                LocalCacheExpiration = TimeSpan.FromMinutes(20),
            }
        );

        return plainOtp;
    }
}
