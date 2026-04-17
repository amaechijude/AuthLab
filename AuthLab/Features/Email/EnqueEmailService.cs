using System.Threading.Channels;

namespace AuthLab.Features.Email;

public class EnqueOtpEmailService(Channel<EmailOtpRequest> emaiChannel)
{
    public async Task EnqueMail(EmailOtpRequest request, CancellationToken ct)
    {
        await emaiChannel.Writer.WriteAsync(request, ct);
    }
}
