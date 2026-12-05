using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Infrastructure.Auth;
using GarageFlow.Infrastructure.Jobs;
using GarageFlow.Infrastructure.Pdf;
using GarageFlow.Infrastructure.Persistence;
using GarageFlow.Infrastructure.Persistence.Interceptors;
using GarageFlow.Infrastructure.Storage;
using Hangfire;
using Hangfire.PostgreSql;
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
                    npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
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

        services.Configure<StorageOptions>(opts =>
        {
            opts.Endpoint = configuration["Storage:Endpoint"] ?? "http://localhost:9000";
            opts.PublicEndpoint = configuration["Storage:PublicEndpoint"];
            opts.AccessKey = configuration["Storage:AccessKey"] ?? "garageflow";
            opts.SecretKey = configuration["Storage:SecretKey"] ?? "garageflow_minio_password";
            opts.BucketName = configuration["Storage:BucketName"] ?? "garageflow-media";
            if (bool.TryParse(configuration["Storage:ForcePathStyle"], out bool forcePathStyle))
            {
                opts.ForcePathStyle = forcePathStyle;
            }
            opts.Region = configuration["Storage:Region"] ?? "us-east-1";
            if (int.TryParse(configuration["Storage:PresignedUploadExpiryMinutes"], out int uploadExpiry) && uploadExpiry > 0)
            {
                opts.PresignedUploadExpiryMinutes = uploadExpiry;
            }
            if (int.TryParse(configuration["Storage:PresignedReadExpiryMinutes"], out int readExpiry) && readExpiry > 0)
            {
                opts.PresignedReadExpiryMinutes = readExpiry;
            }
        });
        services.AddSingleton<IObjectStorageService, MinioS3StorageService>();

        services.Configure<PdfOptions>(opts =>
        {
            opts.GarageName = configuration["GarageInfo:Name"] ?? "GARAGEFLOW AUTO SERVICE CENTER";
            opts.GarageAddress = configuration["GarageInfo:Address"] ?? "Số 88 Phạm Hùng, Nam Từ Liêm, Hà Nội";
            opts.GaragePhone = configuration["GarageInfo:Phone"] ?? "1900 6868 - Hotline: 0901 000 001";
            opts.GarageTaxCode = configuration["GarageInfo:TaxCode"] ?? "0109988776";
            opts.FrontendBaseUrl = configuration["Frontend:BaseUrl"] ?? "http://localhost:5173";
        });
        QuestPdfDocumentService.EnsureInitialized();
        services.AddSingleton<IRepairOrderPdfService, QuestPdfDocumentService>();

        services.AddScoped<ExpireStaleQuotesJob>();
        services.AddScoped<MaintenanceReminderScanJob>();

        bool hangfireEnabled = !bool.TryParse(configuration["Hangfire:Enabled"], out bool hfEnabled) || hfEnabled;
        bool hangfireEnableServer = !bool.TryParse(configuration["Hangfire:EnableServer"], out bool hfServer) || hfServer;

        if (hangfireEnabled)
        {
            services.AddHangfire(config => config
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UsePostgreSqlStorage(
                    c => c.UseNpgsqlConnection(connectionString),
                    new PostgreSqlStorageOptions
                    {
                        SchemaName = "hangfire",
                        PrepareSchemaIfNecessary = true
                    }));

            if (hangfireEnableServer)
            {
                services.AddHangfireServer();
            }
        }

        services.AddScoped<InitialDataSeeder>();

        return services;
    }
}
