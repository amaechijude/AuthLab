using System.Threading.RateLimiting;
using AuthLab.Features.ApiResponseFactory;
using Microsoft.AspNetCore.RateLimiting;

namespace AuthLab.Features.RateLimiting;

public static class RateLimitingExtension
{
    public static void AddRateLimitingFeature(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            // return Api error response when request is rejected
            options.OnRejected = async (context, ct) =>
            {
                context.HttpContext.Response.ContentType = "application/json";
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await context.HttpContext.Response.WriteAsJsonAsync(
                    new ApiError(
                        "RateLimiting",
                        "Too many requests. Please try again later.",
                        StatusCodes.Status429TooManyRequests
                    ),
                    cancellationToken: ct
                );
            };

            // login policy
            options.AddPolicy(
                policyName: RateLimitPolicyKeys.loginTokenBucket,
                context =>
                    RateLimitPartition.GetTokenBucketLimiter(
                        // ip address as key
                        partitionKey: GetClientIp(context),
                        factory: _ => new TokenBucketRateLimiterOptions
                        {
                            TokenLimit = 5,
                            ReplenishmentPeriod = TimeSpan.FromMinutes(1),
                            AutoReplenishment = true,
                            TokensPerPeriod = 1,
                            QueueLimit = 0,
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        }
                    )
            );
        });
    }

    private static string GetClientIp(HttpContext context)
    {
        // cloud flare
        string? cloudflareIp = context.Request.Headers["cf-connecting-ip"];
        if (!string.IsNullOrWhiteSpace(cloudflareIp))
            return cloudflareIp;

        // nginx
        string? nginxIp = context.Request.Headers["x-real-ip"];
        if (!string.IsNullOrWhiteSpace(nginxIp))
            return nginxIp;

        // x forwaderd
        string? forwarded = context.Request.Headers["x-forwarded-for"];
        if (!string.IsNullOrWhiteSpace(forwarded))
        {
            var forwardedIps = forwarded
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim())
                .ToArray();
            if (forwardedIps.Length > 0)
                return forwardedIps[^1];
        }

        // fall back
        var remoteIp = context.Connection.RemoteIpAddress;
        if (remoteIp is not null)
            return remoteIp.ToString();

        return "anonymous";
    }
}
