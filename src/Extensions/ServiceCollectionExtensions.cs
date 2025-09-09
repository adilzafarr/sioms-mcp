using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using System.Net.Http;
using System.Net.Http.Headers;
using sioms_mcp.Services;
using sioms_mcp.Handlers;

namespace sioms_mcp.Extensions
{
    /// <summary>
    /// Extension methods for registering SIOMS services
    /// </summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>
        /// Registers all SIOMS-related services
        /// </summary>
        /// <param name="services">Service collection</param>
        /// <param name="configuration">Configuration</param>
        /// <returns>Service collection for chaining</returns>
        public static IServiceCollection AddSiomsServices(this IServiceCollection services, IConfiguration configuration)
        {
            // Register configuration service
            services.AddSingleton<ConfigurationService>();

            // Register authentication service
            services.AddSingleton<IAuthService, AuthService>();

            // Register the authentication handler
            services.AddTransient<AuthHandler>();

            // Register dedicated auth HttpClient (no AuthHandler) to break DI cycles
            services.AddHttpClient("SiomsAuthClient", (sp, client) =>
            {
                var config = sp.GetRequiredService<ConfigurationService>();
                client.BaseAddress = new Uri(config.BaseUrl);
                client.Timeout = TimeSpan.FromSeconds(config.TimeoutSeconds);
                client.DefaultRequestHeaders.Accept.Clear();
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler()
            {
                // Accept self-signed certificates for development HTTPS
                ServerCertificateCustomValidationCallback = (message, cert, chain, sslPolicyErrors) => true
            });

            // Register HTTP client for SIOMS API with authentication handler
            services.AddHttpClient<ISiomsApiService, SiomsApiService>()
                .AddHttpMessageHandler<AuthHandler>()
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler()
                {
                    // Accept self-signed certificates for development HTTPS
                    ServerCertificateCustomValidationCallback = (message, cert, chain, sslPolicyErrors) => true
                });

            // Validate configuration on startup
            var configService = new ConfigurationService(configuration);
            if (!configService.IsValid())
            {
                var errors = configService.GetValidationErrors();
                throw new InvalidOperationException($"SIOMS configuration is invalid: {string.Join(", ", errors)}");
            }

            return services;
        }
    }
}