using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using FluentValidation;
using Hangfire;
using Microsoft.AspNetCore.HttpOverrides;
using Penloop.Api.Common;
using Penloop.Api.Features.Account;
using Penloop.Api.Features.Admin;
using Penloop.Api.Features.Auth;
using Penloop.Api.Features.ExpertPanel;
using Penloop.Api.Features.ExpertReview;
using Penloop.Api.Features.Findings;
using Penloop.Api.Features.Notifications;
using Penloop.Api.Features.Reports;
using Penloop.Api.Features.Scans;
using Penloop.Api.Features.Websites;
using Penloop.Api.Features.Workers;
using Penloop.Infrastructure;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Email;
using Penloop.Infrastructure.Persistence;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemMessage.Add);
builder.Services.AddExceptionHandler<RuleViolationHandler>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddSignalR();
builder.Services.AddSingleton<HubSessions>();
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");
builder.Services.AddSingleton<ISessionSignOut>(sp => sp.GetRequiredService<HubSessions>());

// Enums travel as snake_case strings ("in_review", "false_positive"), the style the spec uses.
// Numbers are refused, so a client can't send 3 and land on a value nobody meant.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false)));
builder.Services.AddValidatorsFromAssemblyContaining<Program>(ServiceLifetime.Singleton);
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddAuthorizationPolicies();

// One line per feature. Everything a feature needs is inside Features/<Name>.
builder.Services.AddAuthFeature(builder.Configuration, builder.Environment);
builder.Services.AddWebsitesFeature(builder.Configuration);
builder.Services.AddScansFeature(builder.Configuration);
builder.Services.AddFindingsFeature();
builder.Services.AddReportsFeature(builder.Configuration);
builder.Services.AddExpertReviewFeature();
builder.Services.AddNotificationsFeature();
builder.Services.AddAccountFeature();
builder.Services.AddWorkersFeature();
builder.Services.AddAdminFeature();
builder.Services.AddExpertPanelFeature();

// Behind a reverse proxy (hosting is TBD) the connection comes from the proxy, so the client IP
// and https are read from X-Forwarded-For / X-Forwarded-Proto. Only proxies listed in config are
// trusted; anyone else could fake those headers and dodge the per-IP limits.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    foreach (var proxy in builder.Configuration.GetSection("ReverseProxy:KnownProxies").Get<string[]>() ?? [])
    {
        options.KnownProxies.Add(IPAddress.Parse(proxy));
    }
    foreach (var network in builder.Configuration.GetSection("ReverseProxy:KnownNetworks").Get<string[]>() ?? [])
    {
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
    }
});

// The React app runs on another port, so the browser needs CORS.
// AllowCredentials is what lets it send the refresh cookie.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

// Per-IP limit on the public auth endpoints. The per email+IP login rule
// (5 failures / 15 minutes) is separate and lives in AuthService.
var authPermitLimit = builder.Configuration.GetValue("RateLimiting:AuthPermitPerMinute", 20);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(AuthEndpoints.RateLimitPolicy, http =>
        RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = authPermitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    // "Check now" on domain verification: per user, since each call is a real DNS query.
    var domainChecksPerMinute = builder.Configuration.GetValue("RateLimiting:DomainChecksPerMinute", 10);
    options.AddPolicy(DomainEndpoints.DomainCheckRateLimit, http =>
        RateLimitPartition.GetFixedWindowLimiter(
            http.User.FindFirst("sub")?.Value ?? http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = domainChecksPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

var app = builder.Build();

await DataSeeder.SeedAsync(app.Services);

if (SetupCommands.IsSetup(args))
{
    Environment.ExitCode = await SetupCommands.RunAsync(app.Services, args, Console.Out);
    return;
}

if (!app.Environment.IsDevelopment() && !SmtpOptions.IsConfigured(app.Configuration))
{
    app.Logger.LogWarning("Smtp:Host is not set: password reset, invitation and confirmation emails will not be sent.");
}

app.UseForwardedHeaders();
app.UseSecurityHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous(); // /scalar/v1
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseCors();
// Authentication first, so per-user limits can see who is calling.
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapAuthFeature();
app.MapWebsitesFeature();
app.MapScansFeature();
app.MapFindingsFeature();
app.MapReportsFeature();
app.MapExpertReviewFeature();
app.MapNotificationsFeature();
app.MapAccountFeature();
app.MapWorkersFeature();
app.MapAdminFeature();
app.MapExpertPanelFeature();
// for the load balancer / container: 200 Healthy or 503 Unhealthy, no details
app.MapHealthChecks("/health").AllowAnonymous();

if (app.Configuration.GetValue("Jobs:UseHangfire", true))
{
    // From the container, not the static RecurringJob: that one needs JobStorage.Current, which
    // nothing has set yet at this point, so the API would crash on startup.
    var jobs = app.Services.GetRequiredService<IRecurringJobManager>();
    // Recovers scans whose worker died, every minute.
    jobs.AddOrUpdate<ScanMaintenance>("scan-maintenance", job => job.RunAsync(CancellationToken.None), Cron.Minutely());
    // Starts the scheduled scans that are due, every minute.
    jobs.AddOrUpdate<ScheduleRunner>("scheduled-scans", job => job.RunDueAsync(CancellationToken.None), Cron.Minutely());
    // Deletes old sign-in records, but only the kinds that have a retention period in config.
    jobs.AddOrUpdate<SignInCleanup>("sign-in-cleanup", job => job.RunAsync(CancellationToken.None), Cron.Daily(3));

    if (app.Environment.IsDevelopment())
    {
        // Hangfire's dashboard; its default filter only lets requests from this machine in.
        app.UseHangfireDashboard("/hangfire");
    }
}

app.Run();

// lets the integration tests use WebApplicationFactory<Program>
public partial class Program;
