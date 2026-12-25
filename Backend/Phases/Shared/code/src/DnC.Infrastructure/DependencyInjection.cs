using DnC.Application.Auth;
using DnC.Application.Common;
using DnC.Application.Domains;
using DnC.Application.Findings;
using DnC.Application.Projects;
using DnC.Application.Scans;
using DnC.Application.Workers;
using DnC.Application.Workflow;
using DnC.Application.Admin;
using DnC.Application.Organizations;
using DnC.Infrastructure.Organizations;
using DnC.Infrastructure.Admin;
using DnC.Infrastructure.Audit;
using DnC.Infrastructure.Auth;
using DnC.Infrastructure.Authorization;
using DnC.Infrastructure.Domains;
using DnC.Infrastructure.Findings;
using DnC.Infrastructure.Reports;
using DnC.Infrastructure.Email;
using DnC.Infrastructure.Identity;
using DnC.Infrastructure.Jobs;
using DnC.Infrastructure.Persistence;
using DnC.Infrastructure.Projects;
using DnC.Infrastructure.Scans;
using DnC.Infrastructure.Setup;
using DnC.Infrastructure.Workers;
using DnC.Infrastructure.Workflow;
using Hangfire;
using Hangfire.SqlServer;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace DnC.Infrastructure;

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
            .SetApplicationName("DivideAndConquer")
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

        services.AddAuth(configuration, environment);

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<PlatformSetup>();
        services.Configure<RetentionOptions>(configuration.GetSection(RetentionOptions.Section));
        services.AddScoped<SignInCleanup>();
        services.AddScoped<TenantContext>();
        services.AddScoped<IProjectService, ProjectService>();
        services.AddScoped<AuditTrail>();
        services.AddScoped<ScanCanceller>();

        services.Configure<DomainVerificationOptions>(configuration.GetSection(DomainVerificationOptions.Section));
        services.AddSingleton<IDnsTxtLookup, DnsClientTxtLookup>();
        services.AddScoped<IDomainVerificationService, DomainVerificationService>();
        services.AddScoped<IScanAuthorizationService, ScanAuthorizationService>();

        // Phases 4–5: scans and workers
        services.Configure<ScanOptions>(configuration.GetSection(ScanOptions.Section));
        services.AddScoped<ScanGate>();
        services.AddScoped<ScanResults>();
        services.AddScoped<IScanService, ScanService>();
        services.AddScoped<ScanMaintenance>();
        services.AddScoped<WorkerContext>();
        services.AddScoped<WorkerRegistry>();
        services.AddScoped<IWorkerApi, WorkerApi>();

        // Phases 6–7: findings, comparison, PDF reports
        services.AddScoped<IFindingService, FindingService>();
        services.Configure<ReportOptions>(configuration.GetSection(ReportOptions.Section));
        services.AddSingleton<ReportStorage>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<ReportGenerator>();

        // Phase 8: schedules, expert review requests, notifications, account
        services.AddScoped<UserNotifier>();
        services.AddScoped<IScanFinishedHandler, ScanFinishedNotifications>();
        services.AddScoped<IReportReadyHandler, ReportNotifications>();
        services.AddScoped<IScheduleService, ScheduleService>();
        services.AddScoped<ScheduleRunner>();
        services.AddScoped<IExpertReviewService, ExpertReviewService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IEmailVerificationService, EmailVerificationService>();
        services.AddScoped<IOrganizationService, OrganizationService>();

        // Phases 9-10: admin and expert panels
        services.AddScoped<IAdminService, AdminService>();
        services.AddScoped<IMethodologyAdminService, MethodologyAdminService>();
        services.AddScoped<IExpertPanelService, ExpertPanelService>();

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

    private static void AddAuth(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.Section));
        services.Configure<LoginProtectionOptions>(configuration.GetSection(LoginProtectionOptions.Section));
        // Emails carry links with tokens in them. A server left on the localhost default would send
        // links that open nothing, and an http one would send the token in the clear.
        services.AddOptions<FrontendOptions>()
            .Bind(configuration.GetSection(FrontendOptions.Section))
            .Validate(o => environment.IsDevelopment() || o.IsPublicHttps, "Frontend:BaseUrl must be the site's public https address.")
            .ValidateOnStart();

        services.AddSingleton<TokenService>();
        services.AddSingleton<MfaLoginTokens>();

        var jwt = configuration.GetSection(JwtOptions.Section).Get<JwtOptions>() ?? new JwtOptions();
        var signingKey = TokenService.CreateSigningKey(jwt.SigningKey);

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddScheme<AuthenticationSchemeOptions, WorkerKeyHandler>(WorkerKeys.Scheme, null)
            .AddJwtBearer(options =>
            {
                // keep claim names as they are in the token ("sub", "sid", "role")
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = signingKey,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = JwtRegisteredClaimNames.Name,
                    RoleClaimType = "role",
                    ClockSkew = TimeSpan.FromSeconds(30)
                };

                // A JWT can't be cancelled by itself, so every request checks that its session
                // is still active. That is what makes logout and "sign out all devices" work at once.
                // TODO: cache this lookup for a short time if it shows up in profiling.
                options.Events = new JwtBearerEvents
                {
                    // Browsers can't set headers on a WebSocket, so SignalR sends the token in the
                    // query string. Accepted only on /hubs, never on normal API calls.
                    OnMessageReceived = context =>
                    {
                        var token = context.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                        {
                            context.Token = token;
                        }
                        return Task.CompletedTask;
                    },
                    OnTokenValidated = async context =>
                    {
                        var sid = context.Principal?.FindFirst(JwtRegisteredClaimNames.Sid)?.Value;
                        if (!Guid.TryParse(sid, out var sessionId))
                        {
                            context.Fail("Token has no session.");
                            return;
                        }

                        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                        var now = context.HttpContext.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();

                        var active = await db.UserSessions.AnyAsync(
                            s => s.Id == sessionId && s.RevokedAt == null && s.ExpiresAt > now,
                            context.HttpContext.RequestAborted);

                        if (!active)
                        {
                            context.Fail("Session was signed out.");
                        }
                    }
                };
            });

        // Every endpoint needs a signed-in user unless it says .AllowAnonymous().
        // Forgetting RequireAuthorization() on a new endpoint then fails closed, not open.
        services.AddScoped<IAuthorizationHandler, OrgMembershipHandler>();

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(AuthPolicies.OrgMember, p => p
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser()
                .AddRequirements(new OrgMembershipRequirement(ManagersOnly: false)))
            .AddPolicy(AuthPolicies.OrgManager, p => p
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser()
                .AddRequirements(new OrgMembershipRequirement(ManagersOnly: true)))
            .AddPolicy(AuthPolicies.PlatformAdmin, p => p
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                .RequireRole(ApplicationRole.PlatformAdmin))
            .AddPolicy(AuthPolicies.Worker, p => p
                .AddAuthenticationSchemes(WorkerKeys.Scheme)
                .RequireRole(WorkerKeys.Role))
            .AddPolicy(AuthPolicies.Expert, p => p
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                .RequireRole(ApplicationRole.Expert));
    }
}
