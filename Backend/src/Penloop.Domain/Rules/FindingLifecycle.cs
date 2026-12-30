using Penloop.Domain.Entities;
using Penloop.Domain.Enums;

namespace Penloop.Domain.Rules;

/// <summary>Compares what a scan found with what the earlier cycles of the same website found.</summary>
public static class FindingLifecycle
{
    /// <param name="found">The findings of this scan, one per problem.</param>
    /// <param name="latest">The last known row of every problem seen before on this website.</param>
    /// <param name="checkedAgain">The known problems this scan really looked for. Any other one is not fixed, just not checked.</param>
    /// <returns>The rows to save for this scan.</returns>
    public static List<Finding> Apply(
        SecurityScan scan, IEnumerable<Finding> found, IEnumerable<Finding> latest, IReadOnlySet<(string Title, string Asset)> checkedAgain, DateTime now)
    {
        var before = latest.ToDictionary(f => f.Key);
        var rows = new List<Finding>();

        foreach (var finding in found.DistinctBy(f => f.Key))
        {
            var known = before.GetValueOrDefault(finding.Key);
            finding.LifecycleState = known switch
            {
                null => FindingLifecycleState.New,
                { IsOpen: true } => FindingLifecycleState.StillOpen,
                _ => FindingLifecycleState.Regression
            };
            finding.FirstSeenCycle = known?.FirstSeenCycle ?? scan.CycleNumber;
            rows.Add(finding);
            before.Remove(finding.Key);
        }

        foreach (var missing in before.Values.Where(f => f.IsOpen))
        {
            rows.Add(new Finding
            {
                Title = missing.Title,
                Severity = missing.Severity,
                AffectedAsset = missing.AffectedAsset,
                EvidencePayload = missing.EvidencePayload,
                ImpactSummary = missing.ImpactSummary,
                SuggestedFix = missing.SuggestedFix,
                FirstSeenCycle = missing.FirstSeenCycle,
                LifecycleState = checkedAgain.Contains(missing.Key)
                    ? FindingLifecycleState.VerifiedClean
                    : FindingLifecycleState.StillOpen
            });
        }

        foreach (var row in rows)
        {
            row.WebsiteId = scan.WebsiteId;
            row.ScanId = scan.Id;
            row.CreatedAt = now;
        }

        return rows;
    }
}
