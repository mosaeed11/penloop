namespace Penloop.Domain.Scans;

/// <summary>
/// Findings counted by severity (false positives left out) and by how they changed since the previous scan.
/// Stored on the scan row as columns.
/// </summary>
public sealed record ScanSummary(
    int Critical,
    int High,
    int Medium,
    int Low,
    int Info,
    int New,
    int Fixed,
    int Regression)
{
    public static readonly ScanSummary Empty = new(0, 0, 0, 0, 0, 0, 0, 0);

    public int Total => Critical + High + Medium + Low + Info;
}
