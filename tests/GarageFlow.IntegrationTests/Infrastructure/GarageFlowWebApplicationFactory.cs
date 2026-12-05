using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Features.Auth.Dtos;
using GarageFlow.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;

namespace GarageFlow.IntegrationTests.Infrastructure;

[CollectionDefinition("IntegrationTests")]
public sealed class IntegrationTestCollection : ICollectionFixture<GarageFlowWebApplicationFactory>;

public sealed class GarageFlowWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("garageflow_test_db")
        .WithUsername("garageflow")
        .WithPassword("garageflow_test_pw")
        .Build();

    public string ConnectionString => _postgres.GetConnectionString();
    public RecordingWorkshopNotifier Notifier => Services.GetRequiredService<RecordingWorkshopNotifier>();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        // Trigger WebApplicationFactory host startup & InitialDataSeeder once
        using var _ = CreateClient();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString);
        builder.UseSetting("Jwt:Issuer", "GarageFlow.Api");
        builder.UseSetting("Jwt:Audience", "GarageFlow.Client");
        builder.UseSetting("Jwt:Secret", "GarageFlow_IntegrationTests_SuperSecretKey_Min32Chars!");
        builder.UseSetting("RateLimiting:DviPortal:PermitLimit", "200");
        builder.UseSetting("RateLimiting:DviPortal:WindowMinutes", "1");
        builder.UseSetting("Hangfire:EnableServer", "false");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IObjectStorageService>();
            services.AddSingleton<IObjectStorageService, FakeObjectStorageService>();

            services.RemoveAll<IWorkshopNotifier>();
            services.AddSingleton<RecordingWorkshopNotifier>();
            services.AddSingleton<IWorkshopNotifier>(sp => sp.GetRequiredService<RecordingWorkshopNotifier>());
        });
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<HttpClient> CreateAuthenticatedClientAsync(string demoUsername)
    {
        var client = CreateClient();
        var response = await client.PostAsync($"/api/v1/auth/demo-login/{demoUsername}", content: null);
        response.EnsureSuccessStatusCode();

        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions)
            ?? throw new InvalidOperationException("Failed to deserialize AuthResponseDto.");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }

    public async Task<HttpClient> CreateAuthenticatedUserClientAsync(string username, string password = "Password123!")
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { Username = username, Password = password });
        response.EnsureSuccessStatusCode();

        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions)
            ?? throw new InvalidOperationException("Failed to deserialize AuthResponseDto.");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }

    public async Task<TResult> ExecuteDbAsync<TResult>(Func<GarageFlowDbContext, Task<TResult>> action)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GarageFlowDbContext>();
        return await action(db);
    }

    public async Task ExecuteDbAsync(Func<GarageFlowDbContext, Task> action)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GarageFlowDbContext>();
        await action(db);
    }
}
