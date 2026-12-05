using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using GarageFlow.Api.Hubs;
using GarageFlow.Api.Middleware;
using GarageFlow.Api.Security;
using GarageFlow.Api.Services;
using GarageFlow.Application;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Common.Security;
using GarageFlow.Domain.Common;
using GarageFlow.Domain.Enums;
using GarageFlow.Infrastructure;
using GarageFlow.Infrastructure.Jobs;
using GarageFlow.Infrastructure.Persistence;
using Hangfire;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddSignalR()
    .AddJsonProtocol(options =>
    {
        options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });
builder.Services.AddSingleton<IWorkshopNotifier, SignalRWorkshopNotifier>();

int dviPermitLimit = builder.Configuration.GetValue<int?>("RateLimiting:DviPortal:PermitLimit") ?? 30;
int dviWindowMinutes = builder.Configuration.GetValue<int?>("RateLimiting:DviPortal:WindowMinutes") ?? 1;

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "application/problem+json";

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = "Quá nhiều yêu cầu",
            Detail = "Bạn đã gửi quá nhiều yêu cầu trong thời gian ngắn. Vui lòng thử lại sau ít phút.",
            Instance = context.HttpContext.Request.Path,
            Type = "https://httpstatuses.io/429"
        };
        problem.Extensions["errorCode"] = ErrorCodes.RateLimitExceeded;
        await context.HttpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
    };

    options.AddPolicy("DviPortalPolicy", httpContext =>
    {
        string clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: clientIp,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(1, dviPermitLimit),
                Window = TimeSpan.FromMinutes(Math.Max(1, dviWindowMinutes)),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });
});

// AI-RULE-13: Explicit CORS Policy for Polyrepo with AllowCredentials()
string[] allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
{
    options.AddPolicy("GarageFlowCors", policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        }
        else
        {
            policy.AllowAnyOrigin()
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
    });
});

// JWT Bearer + SignalR query string access_token support (AI-RULE-13)
string jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "GarageFlow.Api";
string jwtAudience = builder.Configuration["Jwt:Audience"] ?? "GarageFlow.Client";
string jwtSecret = builder.Configuration["Jwt:Secret"]
    ?? throw new InvalidOperationException("Jwt:Secret is missing.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                string? accessToken = context.Request.Query["access_token"];
                PathString path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            },
            OnChallenge = async context =>
            {
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/problem+json";

                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status401Unauthorized,
                    Title = "Chưa xác thực",
                    Detail = "Token xác thực không hợp lệ hoặc đã hết hạn.",
                    Instance = context.Request.Path
                };
                problem.Extensions["errorCode"] = ErrorCodes.Unauthorized;
                await context.Response.WriteAsJsonAsync(problem);
            },
            OnForbidden = async context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/problem+json";

                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "Không có quyền truy cập",
                    Detail = "Tài khoản hiện tại không có quyền thực hiện thao tác này.",
                    Instance = context.Request.Path
                };
                problem.Extensions["errorCode"] = ErrorCodes.Forbidden;
                await context.Response.WriteAsJsonAsync(problem);
            }
        };
    });

// 4 Authorization Policies
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.AdminOnly, policy => policy.RequireRole(nameof(UserRole.Admin)))
    .AddPolicy(Policies.FrontDesk, policy => policy.RequireRole(nameof(UserRole.Admin), nameof(UserRole.ServiceAdvisor)))
    .AddPolicy(Policies.WarehouseOps, policy => policy.RequireRole(nameof(UserRole.Admin), nameof(UserRole.WarehouseKeeper)))
    .AddPolicy(Policies.OperationsStaff, policy => policy.RequireRole(
        nameof(UserRole.Admin),
        nameof(UserRole.ServiceAdvisor),
        nameof(UserRole.WarehouseKeeper)))
    .AddPolicy(Policies.WorkshopStaff, policy => policy.RequireRole(
        nameof(UserRole.Admin),
        nameof(UserRole.ServiceAdvisor),
        nameof(UserRole.WarehouseKeeper),
        nameof(UserRole.Technician)))
    .AddPolicy(Policies.TechnicianOrAdmin, policy => policy.RequireRole(
        nameof(UserRole.Admin),
        nameof(UserRole.Technician)))
    .AddPolicy(Policies.InspectionStaff, policy => policy.RequireRole(
        nameof(UserRole.Admin),
        nameof(UserRole.ServiceAdvisor),
        nameof(UserRole.Technician)));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "GarageFlow ERP API",
        Version = "v1",
        Description = "Vertical ERP cho Gara Sửa chữa & Bảo dưỡng Ô tô (.NET 8 Clean Architecture)"
    });

    var securityScheme = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Description = "Nhập JWT Bearer token (ví dụ: Bearer {token})",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Reference = new OpenApiReference
        {
            Type = ReferenceType.SecurityScheme,
            Id = JwtBearerDefaults.AuthenticationScheme
        }
    };

    options.AddSecurityDefinition(JwtBearerDefaults.AuthenticationScheme, securityScheme);
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        { securityScheme, Array.Empty<string>() }
    });
});

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment() || builder.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHttpsRedirection();
}

app.UseCors("GarageFlowCors");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

bool hangfireEnabled = !bool.TryParse(builder.Configuration["Hangfire:Enabled"], out bool hfEnabled) || hfEnabled;
bool hangfireDashboardEnabled = !bool.TryParse(builder.Configuration["Hangfire:EnableDashboard"], out bool hfDash) || hfDash;
bool allowAnonymousHangfireInDev = !bool.TryParse(builder.Configuration["Hangfire:AllowAnonymousDashboardInDevelopment"], out bool hfAnon) || hfAnon;

if (hangfireEnabled && hangfireDashboardEnabled)
{
    app.UseHangfireDashboard(
        "/hangfire",
        new DashboardOptions
        {
            DashboardTitle = "GarageFlow ERP — Hangfire Background Jobs",
            Authorization = [new HangfireDashboardAuthorizationFilter(allowAnonymousHangfireInDev && app.Environment.IsDevelopment())]
        },
        app.Services.GetRequiredService<JobStorage>());
}

app.MapControllers();
app.MapHub<WorkshopHub>("/hubs/workshop");

app.MapGet("/health", async (GarageFlowDbContext db, TimeProvider timeProvider, CancellationToken ct) =>
{
    bool canConnect = await db.Database.CanConnectAsync(ct);
    var payload = new
    {
        status = canConnect ? "Healthy" : "Unhealthy",
        service = "garageflow-api",
        database = canConnect ? "Connected" : "Disconnected",
        timestampUtc = timeProvider.GetUtcNow()
    };

    return canConnect
        ? Results.Ok(payload)
        : Results.Json(payload, statusCode: StatusCodes.Status503ServiceUnavailable);
})
.AllowAnonymous()
.WithTags("Health");

if (!EF.IsDesignTime)
{
    using var scope = app.Services.CreateScope();
    var seeder = scope.ServiceProvider.GetRequiredService<InitialDataSeeder>();
    await seeder.SeedAsync();

    if (hangfireEnabled)
    {
        var recurringJobs = scope.ServiceProvider.GetRequiredService<IRecurringJobManager>();
        recurringJobs.AddOrUpdate<ExpireStaleQuotesJob>(
            "expire-stale-quotes",
            job => job.ExecuteAsync(CancellationToken.None),
            "0 1 * * *",
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });

        recurringJobs.AddOrUpdate<MaintenanceReminderScanJob>(
            "maintenance-reminder-scan",
            job => job.ExecuteAsync(CancellationToken.None),
            "0 2 * * *",
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });
    }
}

app.Run();

public partial class Program;
