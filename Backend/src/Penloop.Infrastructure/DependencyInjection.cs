using Hangfire;
using Hangfire.SqlServer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Penloop.Infrastructure.Audit;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Email;
using Penloop.Infrastructure.Identity;
using Penloop.Infrastructure.Jobs;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Infrastructure;

/// <summary>The database, Identity, background jobs and email. Each feature registers its own services.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException(
                "Connection string 'Default' is missing. Set it with: dotnet user-secrets set \"ConnectionStrings:Default\" \"...\"");

        services.TryAddSingleton<ISessionSignOut, NoRealtimeSessions>();
        services.AddScoped<SessionRevocationInterceptor>();
        services.AddDbContext<AppDbContext>((sp, options) => options
            .UseSqlServer(connectionString)
            .AddInterceptors(sp.GetRequiredService<SessionRevocationInterceptor>()));

        // Identity's reset tokens and our MFA login tickets are signed with Data Protection keys.
        // The keys live in the database (data_protection_keys), so a restart or a second instance
        // doesn't make every reset link and MFA ticket invalid.
        services.AddDataProtection()
            .SetApplicationName("PenLoop")
            .PersistKeysToDbContext<AppDbContext>();

        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                // The user name is the email, so allow every character an email can have
                // (o'brien@..., ü...). Email format is checked by the validator and RequireUniqueEmail.
                options.User.AllowedUserNameCharacters = string.Empty;
                options.Password.RequiredLength = 8;
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        // Password reset links expire after 30 minutes.
        services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromMinutes(30));

        services.AddSingleton(TimeProvider.System);

        services.AddScoped<AuditTrail>();

        // Background jobs. Hangfire keeps its queue in the same SQL Server (schema "HangFire").
        // Tests turn it off and run jobs inline, so they don't need a background server.
        if (configuration.GetValue("Jobs:UseHangfire", true))
        {
            services.AddHangfire(config => config
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UseSqlServerStorage(
                    () => new Microsoft.Data.SqlClient.SqlConnection(connectionString),
                    new SqlServerStorageOptions { PrepareSchemaIfNecessary = true, QueuePollInterval = TimeSpan.FromSeconds(5) }));
            services.AddHangfireServer(options => options.WorkerCount = Math.Min(Environment.ProcessorCount, 4));
            services.AddScoped<IJobQueue, HangfireJobQueue>();
        }
        else
        {
            services.AddScoped<IJobQueue, InlineJobQueue>();
        }

        services.AddEmail(configuration, environment);

        return services;
    }

    private static void AddEmail(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        if (SmtpOptions.IsConfigured(configuration))
        {
            services.AddOptions<SmtpOptions>()
                .Bind(configuration.GetSection(SmtpOptions.Section))
                .ValidateOnStart();
            services.AddSingleton<IValidateOptions<SmtpOptions>, SmtpOptionsCheck>();
            services.AddSingleton<IEmailTransport, SmtpTransport>();
            services.AddSingleton<EmailQueue>();
            services.AddSingleton<IEmailSender>(sp => sp.GetRequiredService<EmailQueue>());
            services.AddHostedService(sp => sp.GetRequiredService<EmailQueue>());
        }
        // Writing emails to the log is only safe on a developer's machine: a reset link in a
        // server log lets whoever reads the log into that account.
        else if (environment.IsDevelopment())
        {
            services.AddSingleton<IEmailSender, LoggingEmailSender>();
        }
        else
        {
            services.AddSingleton<IEmailSender, NotConfiguredEmailSender>();
        }
    }
}
