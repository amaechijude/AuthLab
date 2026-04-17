using System.Threading.Channels;

namespace AuthLab.Features.Email;

public static class EmailDependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddEmailFeature()
        {
            return services.AddMailkitConfig().AddEmailService();
        }

        private IServiceCollection AddEmailService()
        {
            // scoped
            services.AddScoped<EnqueOtpEmailService>();

            // singleton
            services.AddSingleton(
                Channel.CreateBounded<EmailOtpRequest>(
                    new BoundedChannelOptions(1000)
                    {
                        FullMode = BoundedChannelFullMode.Wait,
                        SingleReader = true,
                        SingleWriter = false,
                    }
                )
            );

            //hosted
            services.AddHostedService<EmailOtpBackgroundService>();
            return services;
        }

        private IServiceCollection AddMailkitConfig()
        {
            services
                .Configure<MailKitSettings>(options =>
                {
                    DotNetEnv.Env.TraversePath().Load();

                    options.SmtpHost =
                        Environment.GetEnvironmentVariable("SMTP_HOST")
                        ?? throw new ArgumentException("SMPTp_HOST mising from config");

                    options.SmtpPort =
                        Environment.GetEnvironmentVariable("SMTP_PORT")
                        ?? throw new ArgumentException("SMPTP_PORT mising from config");

                    options.Username =
                        Environment.GetEnvironmentVariable("SMTP_USERNAME")
                        ?? throw new ArgumentException("SMPTP_USERNAME mising from config");

                    options.Password =
                        Environment.GetEnvironmentVariable("SMTP_PASSWORD")
                        ?? throw new ArgumentException("SMPT_PASSWORD mising from config");

                    options.FromEmail =
                        Environment.GetEnvironmentVariable("SMTP_FROM_EMAIL")
                        ?? throw new ArgumentException("SMPT_FROM_EMAIL mising from config");

                    options.FromName =
                        Environment.GetEnvironmentVariable("SMTP_FROM_NAME")
                        ?? throw new ArgumentException("SMPT_FROM_NAME mising from config");

                    options.TimeoutInSeconds = 30;
                })
                .AddOptions<MailKitSettings>()
                .ValidateDataAnnotations()
                .ValidateOnStart();

            return services;
        }
    }
}
