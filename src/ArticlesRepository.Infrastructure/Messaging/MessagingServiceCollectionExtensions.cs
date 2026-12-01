using ArticlesRepository.Application.Interfaces;
using ArticlesRepository.Infrastructure.Aws;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ArticlesRepository.Infrastructure.Messaging;

public static class MessagingServiceCollectionExtensions
{
    /// <summary>
    /// Registra o publicador de eventos conforme "Messaging:Provider":
    /// "RabbitMq" (Docker) ou "Sns" (AWS, padrão). Requer <c>AddAwsServices</c> para o SNS.
    /// </summary>
    public static IServiceCollection AddMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        if (MessagingOptions.UsesRabbitMq(configuration[MessagingOptions.ProviderKey]))
        {
            services.AddRabbitMqConnection(configuration);
            services.AddScoped<IEventPublisher, RabbitMqEventPublisher>();
        }
        else
        {
            services.AddScoped<IEventPublisher, SnsEventPublisher>();
        }

        return services;
    }

    public static IServiceCollection AddRabbitMqConnection(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));
        services.AddSingleton<IRabbitMqConnectionProvider, RabbitMqConnectionProvider>();
        return services;
    }
}
