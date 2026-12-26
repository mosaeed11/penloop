namespace Penloop.Domain.Findings;

/// <summary>
/// The rules that label each finding of a finished scan. Kept here, with no database in sight,
/// so they are easy to read and covered by unit tests.
/// </summary>
public static class FindingComparison
{
    /// <param name="inPreviousScan">Present in the previous completed scan of the project.</param>
    /// <param name="seenBefore">Present in any earlier completed scan of the project.</param>
    public static FindingStatus Classify(bool inPreviousScan, bool seenBefore) =>
        !seenBefore ? FindingStatus.New
        : inPreviousScan ? FindingStatus.Persistent
        : FindingStatus.Regression; // it had gone (fixed) and came back

    /// <summary>Comparing two chosen scans: which side has the finding.</summary>
    public static FindingStatus CompareTwo(bool inOlder, bool inNewer) => (inOlder, inNewer) switch
    {
        (false, true) => FindingStatus.New,
        (true, false) => FindingStatus.Fixed,
        (true, true) => FindingStatus.Persistent,
        _ => throw new ArgumentException("The finding is in neither scan.")
    };
}
