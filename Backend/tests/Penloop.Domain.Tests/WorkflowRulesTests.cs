using Penloop.Domain.Common;
using Penloop.Domain.ExpertReviews;
using Penloop.Domain.Methodology;
using Penloop.Domain.Organizations;
using Penloop.Domain.Schedules;
using Penloop.Domain.Workers;

namespace Penloop.Domain.Tests;

public class WorkflowRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(ScheduleFrequency.Daily, "2026-12-02")]
    [InlineData(ScheduleFrequency.Weekly, "2026-12-08")]
    [InlineData(ScheduleFrequency.Monthly, "2027-01-01")]
    public void Next_run_follows_the_frequency(ScheduleFrequency frequency, string expectedDate) =>
        Assert.Equal(DateOnly.Parse(expectedDate), DateOnly.FromDateTime(Schedule.NextAfter(Now, frequency).UtcDateTime));

    [Fact]
    public void A_monthly_schedule_on_the_31st_comes_back_to_the_31st_after_a_short_month()
    {
        var jan31 = new DateTimeOffset(2027, 1, 31, 9, 0, 0, TimeSpan.Zero);
        var schedule = Schedule.Create(Guid.NewGuid(), Guid.NewGuid(), ScheduleFrequency.Monthly, jan31, Guid.NewGuid(), jan31.AddDays(-1));

        schedule.RecordRun(ScheduleRunOutcome.Started, null, null, jan31);
        Assert.Equal(new DateTimeOffset(2027, 2, 28, 9, 0, 0, TimeSpan.Zero), schedule.NextRunAt);

        schedule.RecordRun(ScheduleRunOutcome.Started, null, null, schedule.NextRunAt);
        Assert.Equal(new DateTimeOffset(2027, 3, 31, 9, 0, 0, TimeSpan.Zero), schedule.NextRunAt);
    }

    [Fact]
    public void Missed_runs_are_skipped_not_replayed()
    {
        var schedule = Schedule.Create(Guid.NewGuid(), Guid.NewGuid(), ScheduleFrequency.Daily, Now, Guid.NewGuid(), Now);
        var muchLater = Now.AddDays(5).AddHours(1);

        Assert.True(schedule.IsDue(muchLater));
        schedule.RecordRun(ScheduleRunOutcome.Started, null, Guid.NewGuid(), muchLater);

        Assert.Equal(Now.AddDays(6), schedule.NextRunAt);
        Assert.False(schedule.IsDue(muchLater));
    }

    [Fact]
    public void Paused_schedule_is_never_due_and_resumes_at_the_next_slot()
    {
        var schedule = Schedule.Create(Guid.NewGuid(), Guid.NewGuid(), ScheduleFrequency.Weekly, Now, Guid.NewGuid(), Now);
        schedule.Pause();
        Assert.False(schedule.IsDue(Now.AddDays(30)));

        schedule.Resume(Now.AddDays(10));
        Assert.Equal(Now.AddDays(14), schedule.NextRunAt);
    }

    [Fact]
    public void Worker_state_comes_from_its_heartbeat()
    {
        var worker = Worker.Register("w1", "hash", "dnc_ab12", Now);
        var offlineAfter = TimeSpan.FromSeconds(60);

        Assert.Equal(WorkerState.Offline, worker.StateAt(Now, offlineAfter));

        worker.Heartbeat(150, 40.5, 512, "1.0", null, Now);
        Assert.Equal(WorkerState.Online, worker.StateAt(Now.AddSeconds(30), offlineAfter));
        Assert.Equal(WorkerState.Offline, worker.StateAt(Now.AddMinutes(5), offlineAfter));
        Assert.Equal(100, worker.Load); // clamped

        worker.Disable(Now);
        Assert.Equal(WorkerState.Disabled, worker.StateAt(Now, offlineAfter));
    }

    [Fact]
    public void Expert_request_follows_its_workflow()
    {
        var request = ExpertRequest.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), " please check ", "{}", Guid.NewGuid(), Now);
        Assert.Equal("please check", request.Notes);

        Assert.Throws<DomainRuleException>(() => request.Complete("done", Guid.NewGuid(), Now));

        var expert = Guid.NewGuid();
        request.Assign(Guid.NewGuid(), Now);
        request.Assign(expert, Now); // reassigned before the review started
        request.StartReview(Now);
        Assert.Equal(ExpertRequestStatus.InReview, request.Status);

        Assert.Throws<DomainRuleException>(() => request.Assign(Guid.NewGuid(), Now));
        Assert.Throws<DomainRuleException>(() => request.Cancel(Now));

        request.Complete("Two issues confirmed.", Guid.NewGuid(), Now);
        Assert.Equal(ExpertRequestStatus.Completed, request.Status);
        Assert.Equal(expert, request.AssignedExpertId);
        Assert.False(request.IsOpen);
    }

    [Fact]
    public void Released_methodology_is_frozen()
    {
        var version = MethodologyVersion.Draft("1.0", null, null, Now);
        Assert.Throws<DomainRuleException>(() => version.Release(0, Now));

        var test = MethodologyTest.Define(version, "dnc-inj-001", "SQL injection", "Injection", "A05", null, null, false);
        version.Release(1, Now);

        Assert.Equal("DNC-INJ-001", test.TestId);
        Assert.Throws<DomainRuleException>(() =>
            test.Update(version, "DNC-INJ-001", "Renamed", "Injection", null, null, null, false));
        Assert.Throws<DomainRuleException>(() =>
            MethodologyTest.Define(version, "DNC-NEW-001", "New", "X", null, null, null, false));

        var next = MethodologyVersion.Draft("1.1", "adds XSS", null, Now);
        var copy = test.CopyTo(next);
        Assert.Equal(next.Id, copy.VersionId);
    }

    [Fact]
    public void Nobody_becomes_or_stops_being_owner_through_roles_or_invitations()
    {
        var org = Organization.Create("Acme", Guid.NewGuid(), Now);
        var owner = org.Members.Single();

        Assert.Throws<DomainRuleException>(() => owner.ChangeRole(OrgRole.Member));
        Assert.Throws<DomainRuleException>(() => OrgMember.Join(org.Id, Guid.NewGuid(), OrgRole.Owner, Now));
        Assert.Throws<DomainRuleException>(() =>
            OrgInvitation.Create(org.Id, "a@b.com", OrgRole.Owner, "h", owner.UserId, Now, TimeSpan.FromDays(7)));

        var member = OrgMember.Join(org.Id, Guid.NewGuid(), OrgRole.Member, Now);
        member.ChangeRole(OrgRole.Admin);
        Assert.True(member.CanManage);
    }

    [Fact]
    public void Invitation_can_be_used_once_and_expires()
    {
        var invitation = OrgInvitation.Create(Guid.NewGuid(), " Ali@Example.com ", OrgRole.Member, "h", Guid.NewGuid(), Now, TimeSpan.FromDays(7));
        Assert.Equal("ali@example.com", invitation.Email);

        Assert.False(invitation.IsPending(Now.AddDays(8)));
        invitation.Accept(Now.AddDays(1));
        Assert.Throws<DomainRuleException>(() => invitation.Accept(Now.AddDays(2)));
    }
}
