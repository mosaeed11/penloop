namespace Penloop.Domain.Findings;

/// <summary>Ordered from least to most serious, so sorting descending puts Critical first.</summary>
public enum Severity
{
    Info,
    Low,
    Medium,
    High,
    Critical
}

/// <summary>
/// How a finding changed compared with the previous completed scan of the same project.
/// The team still has to confirm the line between Reopened and Regression (TBD); the rules used here:
/// Regression = it was fixed (gone in a scan) and came back with the same fingerprint.
/// Reopened   = someone marked it as a false positive, and an expert later confirmed it is real.
/// </summary>
public enum FindingStatus
{
    New,
    Persistent,
    Regression,
    Reopened,
    Fixed
}

public enum FindingSource
{
    Automated,
    Manual
}

/// <summary>An expert's verdict on an automated finding.</summary>
public enum ValidationStatus
{
    Pending,
    Confirmed,
    FalsePositive
}
