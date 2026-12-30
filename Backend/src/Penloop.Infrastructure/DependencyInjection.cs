using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Penloop.Domain.Entities;
using Penloop.Infrastructure.Email;
using Penloop.Infrastructure.Persistence;
using Penloop.Infrastructure.Security;
using Penloop.Infrastructure.Services;

namespace Penloop.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddOptions<JwtOptions>().BindConfiguration("Jwt")
            .Validate(o => Encoding.UTF8.GetByteCount(o.SecretKey) >= 32, "Jwt:SecretKey is missing or shorter than 32 characters. See Backend/README.md.")
            .ValidateOnStart();
        services.AddOptions<EncryptionOptions>().BindConfiguration("Encryption")
            .Validate(o => o.IsValid(), "Encryption:Key must be 32 random bytes in base64. See Backend/README.md.")
            .ValidateOnStart();

        services.AddOptions<EmailOptions>().BindConfiguration("Email")
            .Validate(o => o.IsValid(), "Email needs WebsiteUrl, and Host with From (or Folder in development). See Backend/README.md.")
            .ValidateOnStart();

        services.AddDbContext<PenloopDbContext>(options =>
        {
            var connection = config.GetConnectionString("DefaultConnection");
            if (string.IsNullOrWhiteSpace(connection))
            {
                throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not set. See Backend/README.md.");
            }
            options.UseMySql(connection, new MySqlServerVersion(new Version(8, 4, 0)));
        });

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddSingleton<SecretProtector>();
        services.AddSingleton<JwtTokenService>();
        services.AddSingleton<TwoFactorService>();
        services.AddSingleton<IDnsTxtLookup, DnsTxtLookup>();
        services.AddSingleton<EmailMessages>();
        services.AddSingleton<EmailQueue>();
        services.AddSingleton<IEmailSender>(provider => provider.GetRequiredService<EmailQueue>());
        services.AddHostedService(provider => provider.GetRequiredService<EmailQueue>());
        services.AddSingleton<DnsVerificationService>();
        services.AddSingleton<ReportExportService>();

        services.AddHttpClient(WebScanEngine.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("PenLoop-Scanner/1.0");
        }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            AllowAutoRedirect = false, // a redirect could leave the scope
            UseCookies = false,
            UseProxy = false,
            ConnectCallback = PublicNetwork.ConnectAsync
        });
        services.AddSingleton<IScanEngine, WebScanEngine>();
        services.AddScoped<ScanQueue>();
        services.AddScoped<ScanProcessor>();
        services.AddOptions<ScanWorkerOptions>().BindConfiguration("ScanWorker")
            .Validate(o => o.MaxParallelScans is >= 1 and <= 20, "ScanWorker:MaxParallelScans must be from 1 to 20.")
            .ValidateOnStart();
        if (config.GetValue("ScanWorker:Enabled", true))
        {
            services.AddHostedService<ScanEngineWorker>();
        }

        return services;
    }
}
