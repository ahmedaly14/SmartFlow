using Hangfire;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartFlow.Application.Common;
using SmartFlow.Infrastructure.Identity;
using SmartFlow.Infrastructure.Persistence;
using SmartFlow.Infrastructure.Services;

namespace SmartFlow.Infrastructure;

public static class InfrastructureServiceRegistration
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddScoped<AuditSaveChangesInterceptor>();

        var inMemory = config["Database:Provider"] == "InMemory";   // used by the integration tests only
        var connection = config.GetConnectionString("DefaultConnection") ?? string.Empty;
        if (!inMemory && connection.Length == 0) throw new InvalidOperationException("ConnectionStrings:DefaultConnection is missing.");
        services.AddDbContext<ApplicationDbContext>((sp, options) =>
        {
            if (inMemory)
                options.UseInMemoryDatabase(config["Database:InMemoryName"] ?? "smartflow")
                       .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning));
            else
                options.UseSqlServer(connection);
            options.AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>());
        });
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());

        services.AddIdentityCore<ApplicationUser>(o =>
            {
                o.Password.RequiredLength = 8;
                o.Password.RequireNonAlphanumeric = false;
                o.User.RequireUniqueEmail = true;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();

        services.Configure<JwtOptions>(config.GetSection(JwtOptions.Section));
        services.AddScoped<TokenService>();
        services.AddScoped<IIdentityService, IdentityService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<DbSeeder>();
        services.AddScoped<LowStockDigestJob>();
        services.AddScoped<RefreshTokenCleanupJob>();

        var redis = config.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redis)) services.AddStackExchangeRedisCache(o => { o.Configuration = redis; o.InstanceName = "smartflow:"; });
        else services.AddDistributedMemoryCache();
        services.AddSingleton<ICacheService, CacheService>();

        if (config.GetValue("Hangfire:Enabled", true))
        {
            services.AddHangfire(c => c.SetDataCompatibilityLevel(CompatibilityLevel.Version_180).UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings().UseSqlServerStorage(connection));
            services.AddHangfireServer();
        }
        return services;
    }
}
