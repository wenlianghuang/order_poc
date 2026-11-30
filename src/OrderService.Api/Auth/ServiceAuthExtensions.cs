using OrderService.Infrastructure.Security;

namespace OrderService.Api.Auth;

public static class ServiceAuthExtensions
{
    public static readonly object RequireApiKeyMetadata = new();

    public static IServiceCollection AddServiceAuth(this IServiceCollection services, IConfiguration configuration)
    {
        var apiKey = ServiceApiKey.ReadRequired(configuration);
        services.AddSingleton(new ServiceAuthOptions { ApiKey = apiKey });
        return services;
    }

    public static RouteHandlerBuilder RequireServiceApiKey(this RouteHandlerBuilder builder)
    {
        return builder
            .WithMetadata(RequireApiKeyMetadata)
            .AddEndpointFilter(async (context, next) =>
            {
                var options = context.HttpContext.RequestServices.GetRequiredService<ServiceAuthOptions>();
                var provided = context.HttpContext.Request.Headers[ServiceApiKey.HeaderName].FirstOrDefault();
                if (!ServiceApiKey.Matches(provided, options.ApiKey))
                    return Results.Unauthorized();

                return await next(context);
            });
    }
}
