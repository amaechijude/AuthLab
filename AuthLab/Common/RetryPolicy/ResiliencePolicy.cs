using System.Net.Sockets;
using MailKit.Net.Smtp;
using Polly;
using Polly.Retry;

namespace AuthLab.Common.RetryPolicy;

public static class ResiliencePolicy
{
    public static AsyncRetryPolicy MailkitRetryPolicy(ILogger logger)
    {
        var retryPolicy = Policy
            .Handle<SmtpCommandException>(ex => (int)ex.StatusCode >= 500)
            .Or<SmtpProtocolException>()
            .Or<SocketException>()
            .Or<IOException>()
            .Or<TimeoutException>()
            .WaitAndRetryAsync(
                retryCount: 3,
                sleepDurationProvider: retryAttempt =>
                    TimeSpan.FromSeconds(Math.Pow(2, retryAttempt))
                    + TimeSpan.FromMilliseconds(Random.Shared.Next(0, 1000)),
                onRetry: (exception, timespan, retryAttempt, _) =>
                {
                    if (retryAttempt == 3)
                        logger.LogWarning(
                            exception,
                            "[Mail] Retry attempt {RetryAttempt} after {Delay:F1}s — {ExceptionType}: {Message}",
                            retryAttempt,
                            timespan.TotalSeconds,
                            exception.GetType().Name,
                            exception.Message
                        );
                }
            );

        // return Policy.WrapAsync(retryPolicy);
        return retryPolicy;
    }
}
