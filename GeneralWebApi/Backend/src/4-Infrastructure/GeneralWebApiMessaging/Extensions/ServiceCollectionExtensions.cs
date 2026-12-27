using GeneralWebApi.Messaging.Configuration;
using GeneralWebApi.Messaging.Consumers;
using GeneralWebApi.Messaging.Services;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace GeneralWebApi.Messaging.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers RabbitMQ (MassTransit) and email message publishing. When <see cref="RabbitMqSettings.Enabled"/> is false, registers <see cref="NoOpEmailMessagePublisher"/> so the API starts without a broker.
    /// </summary>
    public static IServiceCollection AddRabbitMqMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        // configurazione del broker RabbitMQ
        services.Configure<RabbitMqSettings>(configuration.GetSection(RabbitMqSettings.SectionName));

        // ottengo la configurazione del broker RabbitMQ
        var settings = configuration.GetSection(RabbitMqSettings.SectionName).Get<RabbitMqSettings>() ?? new RabbitMqSettings();

        // per il controllo di salute del broker RabbitMQ

        services.AddSingleton<IRabbitMqHealthService, RabbitMqHealthService>();

        if (settings.Enabled)
        {
            services.AddReceiveEndpointObserver<RabbitMqConnectionObserver>();

            services.AddMassTransit(x =>
            {
                x.AddConsumer<SendPasswordResetEmailConsumer>();
                x.AddConsumer<SendLeaveDecisionEmailConsumer>();
                x.AddConsumer<SendContractReminderEmailConsumer>();

                x.UsingRabbitMq((context, cfg) =>
                {
                    var opts = context.GetRequiredService<IOptions<RabbitMqSettings>>().Value;
                    cfg.Host(opts.Host, opts.Port, opts.VirtualHost, h =>
                    {
                        h.Username(opts.Username);
                        h.Password(opts.Password);
                    });

                    // Retries must fit in the 30 minutes the reset token is valid
                    cfg.UseMessageRetry(r => r.Intervals(
                        TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2)));

                    cfg.ConfigureEndpoints(context);
                });
            });

            services.AddScoped<IEmailMessagePublisher, EmailMessagePublisher>();
        }
        else
        {
            services.AddSingleton<IEmailMessagePublisher, NoOpEmailMessagePublisher>();
        }

        return services;
    }
}
