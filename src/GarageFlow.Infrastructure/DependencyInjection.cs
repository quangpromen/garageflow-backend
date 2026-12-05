using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Infrastructure.Auth;
using GarageFlow.Infrastructure.Persistence;
using GarageFlow.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GarageFlow.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        string connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is missing.");

        services.AddScoped<AuditableEntitySaveChangesInterceptor>();

        services.AddDbContext<GarageFlowDbContext>((sp, options) =>
        {
            var interceptor = sp.GetRequiredService<AuditableEntitySaveChangesInterceptor>();
            options.UseNpgsql(connectionString, npgsql =>
                {
                    npgsql.MigrationsAssembly(typeof(GarageFlowDbContext).Assembly.FullName);
                })
                .UseSnakeCaseNamingConvention()
                .AddInterceptors(interceptor);
        });

        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<GarageFlowDbContext>());

        services.Configure<JwtOptions>(opts =>
        {
            opts.Issuer = configuration["Jwt:Issuer"] ?? "GarageFlow.Api";
            opts.Audience = configuration["Jwt:Audience"] ?? "GarageFlow.Client";
            opts.Secret = configuration["Jwt:Secret"] ?? throw new InvalidOperationException("Jwt:Secret is missing.");
            if (int.TryParse(configuration["Jwt:ExpiryMinutes"], out int expiry) && expiry > 0)
            {
                opts.ExpiryMinutes = expiry;
            }
        });

        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddScoped<InitialDataSeeder>();

        return services;
    }
}
