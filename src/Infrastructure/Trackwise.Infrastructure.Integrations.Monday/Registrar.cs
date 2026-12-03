using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Trackwise.Application.Abstractions.Integrations.Monday;

namespace Trackwise.Infrastructure.Integrations.Monday;

public static class Registrar
{
    /// <summary>Monday.com API client for the CCL Sales &amp; Booking board sync.</summary>
    public static IServiceCollection AddMondayIntegration(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<MondaySyncOptions>(configuration.GetSection(MondaySyncOptions.SectionName));
        services.AddHttpClient<IMondayClient, MondayClient>(client =>
        {
            client.BaseAddress = new Uri(MondayClient.Endpoint);
            client.Timeout = TimeSpan.FromSeconds(60);
        });
        services.AddHttpClient<IMondayBoardReader, MondayBoardReader>(client =>
        {
            client.BaseAddress = new Uri(MondayClient.Endpoint);
            client.Timeout = TimeSpan.FromSeconds(60);
        });
        return services;
    }
}
