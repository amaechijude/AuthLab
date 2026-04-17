using System.Threading.Channels;
using AuthLab.Common.RetryPolicy;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using Polly.CircuitBreaker;
using Polly.Retry;

namespace AuthLab.Features.Email;

public sealed class EmailOtpBackgroundService(
    IHostEnvironment environment,
    ILogger<EmailOtpBackgroundService> logger,
    Channel<EmailOtpRequest> emaiChannel,
    IOptions<MailKitSettings> mailKitOptions
) : BackgroundService
{
    private readonly AsyncRetryPolicy _mailPolicy = ResiliencePolicy.MailkitRetryPolicy(logger);
    private readonly MailKitSettings _mailKitOptions = mailKitOptions.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (
            var email in emaiChannel.Reader.ReadAllAsync(cancellationToken: stoppingToken)
        )
        {
            try
            {
                await SendAsync(email, stoppingToken);
            }
            catch (Exception e)
            {
                logger.LogError(
                    "Exeption occured while sending mail to {mail}. on {erro}",
                    email.UserEmail,
                    e.Message
                );
            }
        }
    }

    private async Task SendAsync(EmailOtpRequest msg, CancellationToken ct)
    {
        var mimeMessage = new MimeMessage();
        mimeMessage.From.Add(
            new MailboxAddress(_mailKitOptions.FromName, _mailKitOptions.FromEmail)
        );
        mimeMessage.To.Add(new MailboxAddress(msg.Name, msg.UserEmail));

        mimeMessage.Subject = msg.Subject;

        mimeMessage.Body = new TextPart("html") { Text = msg.PlainOtp };

        if (environment.IsProduction())
        {
            await SendViaMailKitAsync(mimeMessage, ct);
        }
        else
        {
            await SendToLogger(msg, ct);
        }
    }

    private async Task SendToLogger(EmailOtpRequest request, CancellationToken ct)
    {
        await Task.Delay(1000, ct);
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation(
                "Otp -> {otp} /n email -> {email}",
                request.PlainOtp,
                request.UserEmail
            );
    }

    private async Task SendViaMailKitAsync(MimeMessage mimeMessage, CancellationToken ct)
    {
        try
        {
            await _mailPolicy.ExecuteAsync(async () =>
            {
                using var client = new SmtpClient();

                try
                {
                    var secureSocketOptions = environment.IsProduction()
                        ? SecureSocketOptions.StartTls
                        : SecureSocketOptions.None;

                    client.Timeout = _mailKitOptions.TimeoutInSeconds * 1000; // miliseconds

                    await client.ConnectAsync(
                        host: _mailKitOptions.SmtpHost,
                        port: Convert.ToInt32(_mailKitOptions.SmtpPort),
                        options: secureSocketOptions,
                        cancellationToken: ct
                    );

                    await client.AuthenticateAsync(
                        userName: _mailKitOptions.Username,
                        password: _mailKitOptions.Password,
                        cancellationToken: ct
                    );

                    await client.SendAsync(message: mimeMessage, cancellationToken: ct);
                }
                finally
                {
                    await client.DisconnectAsync(quit: true, cancellationToken: ct);
                }
            });
        }
        catch (BrokenCircuitException ex)
        {
            logger.LogError(ex, "[Mail] Send aborted — circuit is open, SMTP has been unavailable");
            //throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "[Mail] Failed to send email after all retry attempts");
            //throw;
        }
    }
}

public sealed record EmailOtpRequest(
    string UserEmail,
    string PlainOtp,
    string Name,
    string Subject
);
