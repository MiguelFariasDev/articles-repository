using ArticlesRepository.Application.Interfaces;
using ArticlesRepository.Infrastructure.Aws;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ArticlesRepository.Infrastructure.Messaging;

public static class MessagingServiceCollectionExtensions
{
    // Escolhe RabbitMQ ou SNS pelo Messaging:Provider. O SNS depende do AddAwsServices.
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
