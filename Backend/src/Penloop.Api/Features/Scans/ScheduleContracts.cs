using FluentValidation;
using Penloop.Domain.Schedules;
using Penloop.Infrastructure.Common;

namespace Penloop.Api.Features.Scans;

public sealed record CreateScheduleRequest(ScheduleFrequency Frequency, DateTimeOffset? FirstRunAt);

public sealed record UpdateScheduleRequest(ScheduleFrequency? Frequency, DateTimeOffset? NextRunAt, bool? IsActive);

public sealed record ScheduleResponse(
    Guid Id,
    Guid ProjectId,
    ScheduleFrequency Frequency,
    bool IsActive,
    DateTimeOffset NextRunAt,
    DateTimeOffset? LastRunAt,
    ScheduleRunOutcome? LastRunOutcome,
    string? LastRunMessage,
    Guid? LastScanId);

public interface IScheduleService
{
    Task<Result<ScheduleResponse?>> GetForProjectAsync(Guid projectId, CancellationToken ct);
    Task<Result<ScheduleResponse>> CreateAsync(Guid projectId, CreateScheduleRequest request, CancellationToken ct);
    Task<Result<ScheduleResponse>> UpdateAsync(Guid scheduleId, UpdateScheduleRequest request, CancellationToken ct);
    Task<Result> DeleteAsync(Guid scheduleId, CancellationToken ct);
}

public sealed class CreateScheduleRequestValidator : AbstractValidator<CreateScheduleRequest>
{
    public CreateScheduleRequestValidator() => RuleFor(x => x.Frequency).IsInEnum();
}

public sealed class UpdateScheduleRequestValidator : AbstractValidator<UpdateScheduleRequest>
{
    public UpdateScheduleRequestValidator()
    {
        RuleFor(x => x.Frequency).IsInEnum().When(x => x.Frequency is not null);
        RuleFor(x => x).Must(x => x.Frequency is not null || x.NextRunAt is not null || x.IsActive is not null)
            .WithMessage("Nothing to change.");
    }
}
