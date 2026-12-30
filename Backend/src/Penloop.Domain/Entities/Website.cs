using Penloop.Domain.Enums;

namespace Penloop.Domain.Entities;

public class Website
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public required string Name { get; set; }

    /// <summary>Host name only, lower case: "app.acme.com".</summary>
    public required string Domain { get; set; }

    public required string DnsTxtToken { get; set; }
    public VerificationStatus VerificationStatus { get; set; } = VerificationStatus.Pending;
    public DateTime? VerifiedAt { get; set; }

    /// <summary>How often the scan repeats by itself. OneTime means it doesn't.</summary>
    public ScanCadence ScanCadence { get; set; } = ScanCadence.OneTime;

    public DateTime? NextScanAt { get; set; }
    public DateTime CreatedAt { get; set; }

    public Organization? Organization { get; set; }
    public WebsiteScope? Scope { get; set; }
    public List<SecurityScan> Scans { get; set; } = [];

    public void Repeat(ScanCadence cadence, DateTime now)
    {
        ScanCadence = cadence;
        NextScanAt = cadence switch
        {
            ScanCadence.Weekly => now.AddDays(7),
            ScanCadence.Monthly => now.AddMonths(1),
            _ => null
        };
    }

    /// <summary>The two conditions for sending any request to this website.</summary>
    public bool CanBeTested(DateTime now) =>
        VerificationStatus == VerificationStatus.Verified && Scope is not null && Scope.IsValid(now);
}
