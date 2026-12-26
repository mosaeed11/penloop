using Penloop.Domain.Authorizations;
using Penloop.Domain.Common;
using Penloop.Domain.Projects;
using Penloop.Domain.Scans;

namespace Penloop.Domain.Tests;

public class ScanStateMachineTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid WorkerId = Guid.NewGuid();

    [Fact]
    public void New_scan_is_queued_with_the_authorization_profile()
    {
        var scan = NewScan(TestProfile.Advanced);

        Assert.Equal(ScanStatus.Queued, scan.Status);
        Assert.Null(scan.Stage);
        Assert.Equal(TestProfile.Advanced, scan.Profile);
        Assert.True(scan.IsActive);
    }

    [Fact]
    public void Happy_path_runs_every_stage_then_completes()
    {
        var scan = NewScan();

        scan.Claim(WorkerId, Now);
        Assert.Equal(ScanStatus.Running, scan.Status);
        Assert.Equal(ScanStage.Recon, scan.Stage);
        Assert.Equal(WorkerId, scan.WorkerId);

        scan.AdvanceTo(ScanStage.Enumeration, Now.AddMinutes(1));
        scan.AdvanceTo(ScanStage.Testing, Now.AddMinutes(2));
        scan.AdvanceTo(ScanStage.Reporting, Now.AddMinutes(3));
        scan.Complete(ScanSummary.Empty with { High = 2 }, isBaseline: true, Now.AddMinutes(4));

        Assert.Equal(ScanStatus.Completed, scan.Status);
        Assert.True(scan.IsBaseline);
        Assert.Equal(2, scan.Summary.High);
        Assert.Equal(Now.AddMinutes(4), scan.FinishedAt);
        Assert.False(scan.IsActive);
    }

    [Fact]
    public void Stages_can_skip_forward_but_never_go_back()
    {
        var scan = Running();
        scan.AdvanceTo(ScanStage.Testing, Now);

        var error = Assert.Throws<DomainRuleException>(() => scan.AdvanceTo(ScanStage.Enumeration, Now));
        Assert.Equal("scan_stage_backwards", error.Code);
    }

    [Fact]
    public void Repeating_the_current_stage_only_refreshes_progress()
    {
        var scan = Running();
        scan.AdvanceTo(ScanStage.Recon, Now.AddMinutes(5));

        Assert.Equal(ScanStage.Recon, scan.Stage);
        Assert.Equal(Now.AddMinutes(5), scan.LastProgressAt);
    }

    [Fact]
    public void Queued_scan_cannot_advance_or_complete()
    {
        var scan = NewScan();

        Assert.Throws<DomainRuleException>(() => scan.AdvanceTo(ScanStage.Testing, Now));
        Assert.Throws<DomainRuleException>(() => scan.Complete(ScanSummary.Empty, false, Now));
    }

    [Fact]
    public void Running_scan_cannot_be_claimed_again()
    {
        var scan = Running();
        Assert.Throws<DomainRuleException>(() => scan.Claim(Guid.NewGuid(), Now));
    }

    [Fact]
    public void Cancelling_a_queued_scan_stops_it_at_once()
    {
        var scan = NewScan();

        var mustTellWorker = scan.RequestCancel(Now);

        Assert.False(mustTellWorker);
        Assert.Equal(ScanStatus.Cancelled, scan.Status);
    }

    [Fact]
    public void Cancelling_a_running_scan_waits_for_the_worker()
    {
        var scan = Running();

        var mustTellWorker = scan.RequestCancel(Now);
        Assert.True(mustTellWorker);
        Assert.Equal(ScanStatus.Cancelling, scan.Status);
        Assert.True(scan.IsActive);

        Assert.False(scan.RequestCancel(Now)); // second click does nothing

        scan.ConfirmCancelled(Now.AddSeconds(30));
        Assert.Equal(ScanStatus.Cancelled, scan.Status);
    }

    [Fact]
    public void Cancelling_scan_cannot_complete()
    {
        var scan = Running();
        scan.RequestCancel(Now);

        Assert.Throws<DomainRuleException>(() => scan.Complete(ScanSummary.Empty, false, Now));
    }

    [Theory]
    [InlineData(ScanStatus.Completed)]
    [InlineData(ScanStatus.Failed)]
    [InlineData(ScanStatus.Cancelled)]
    public void Finished_scan_cannot_fail_or_be_cancelled(ScanStatus finished)
    {
        var scan = Finished(finished);

        Assert.Throws<DomainRuleException>(() => scan.Fail("late", Now));
        Assert.Throws<DomainRuleException>(() => scan.RequestCancel(Now));
    }

    [Fact]
    public void Fail_keeps_a_trimmed_reason()
    {
        var scan = Running();

        scan.Fail(new string('x', 5000), Now);

        Assert.Equal(ScanStatus.Failed, scan.Status);
        Assert.Equal(Scan.FailureReasonMaxLength, scan.FailureReason!.Length);
    }

    [Fact]
    public void Scan_of_a_dead_worker_goes_back_to_the_queue()
    {
        var scan = Running();

        Assert.True(scan.ReturnToQueue(Now));

        Assert.Equal(ScanStatus.Queued, scan.Status);
        Assert.Null(scan.WorkerId);
        Assert.Null(scan.Stage);

        scan.Claim(Guid.NewGuid(), Now); // another worker can take it
        Assert.Equal(ScanStatus.Running, scan.Status);
    }

    [Fact]
    public void A_scan_that_keeps_losing_its_worker_fails_after_the_last_attempt()
    {
        var scan = Running(); // attempt 1
        for (var attempt = 2; attempt <= Scan.MaxAttempts; attempt++)
        {
            Assert.True(scan.ReturnToQueue(Now));
            scan.Claim(Guid.NewGuid(), Now);
        }

        Assert.False(scan.ReturnToQueue(Now));
        Assert.Equal(ScanStatus.Failed, scan.Status);
        Assert.Contains("attempts", scan.FailureReason);
    }

    private static Scan NewScan(TestProfile profile = TestProfile.Basic) =>
        Scan.Queue(Authorization(profile), Guid.NewGuid(), ScanTrigger.Manual, Guid.NewGuid(), null, Now);

    private static Scan Running()
    {
        var scan = NewScan();
        scan.Claim(WorkerId, Now);
        return scan;
    }

    private static Scan Finished(ScanStatus status)
    {
        var scan = status == ScanStatus.Cancelled ? NewScan() : Running();
        switch (status)
        {
            case ScanStatus.Completed: scan.Complete(ScanSummary.Empty, false, Now); break;
            case ScanStatus.Failed: scan.Fail("boom", Now); break;
            case ScanStatus.Cancelled: scan.RequestCancel(Now); break;
        }
        return scan;
    }

    internal static ScanAuthorization Authorization(TestProfile profile = TestProfile.Basic)
    {
        var domain = ProjectDomain.Create(Guid.NewGuid(), Guid.NewGuid(), "example.com");
        domain.IssueToken("t", Now);
        domain.RecordCheck(DomainCheckOutcome.Verified, Now);
        return ScanAuthorization.Sign(domain, ["example.com"], [], profile, "Office hours only.", "v1",
            Guid.NewGuid(), null, Now.AddDays(30), Now);
    }
}
