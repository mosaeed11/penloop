using Penloop.Api.Common;
using Penloop.Api.Features.ExpertReview;
using Penloop.Domain.ExpertReviews;

namespace Penloop.Api.Features.ExpertPanel;

/// <summary>Phase 10: the expert panel.</summary>
public static class ExpertPanelEndpoints
{
    public static IEndpointRouteBuilder MapExpertPanelEndpoints(this IEndpointRouteBuilder app)
    {
        var expert = app.MapGroup("/api/v1/expert").WithTags("Expert").RequireAuthorization(AuthPolicies.Expert);

        expert.MapGet("/requests", async (EnumQuery<ExpertRequestStatus>? status, IExpertPanelService svc, CancellationToken ct) =>
                Results.Ok(await svc.RequestsAsync(status?.Value, ct)))
            .WithSummary("Requests assigned to me");
        expert.MapGet("/requests/{id:guid}", async (Guid id, IExpertPanelService svc, CancellationToken ct) => (await svc.OpenAsync(id, ct)).ToOk())
            .WithSummary("Open the assessment package. The first open starts the review; every open is audited");
        expert.MapPost("/requests/{id:guid}/validate", async (Guid id, ValidateFindingRequest request, IExpertPanelService svc, CancellationToken ct) =>
                (await svc.ValidateAsync(id, request, ct)).ToOk())
            .Validate<ValidateFindingRequest>()
            .WithSummary("confirmed or false_positive. Confirming a finding the client dismissed reopens it");
        expert.MapPost("/requests/{id:guid}/fixed", async (Guid id, MarkFindingFixedRequest request, IExpertPanelService svc, CancellationToken ct) =>
                (await svc.MarkFixedAsync(id, request, ct)).ToNoContent())
            .Validate<MarkFindingFixedRequest>()
            .WithSummary("The expert checked by hand and it is gone. Later scans stop carrying it; finding it again is a regression");
        expert.MapPost("/requests/{id:guid}/findings", async (Guid id, ManualFindingRequest request, IExpertPanelService svc, CancellationToken ct) =>
                (await svc.AddFindingAsync(id, request, ct)).ToOk())
            .Validate<ManualFindingRequest>()
            .WithSummary("Add a finding found by hand (source = manual)");
        expert.MapPost("/requests/{id:guid}/messages", async (Guid id, ExpertMessageRequest request, IExpertPanelService svc, CancellationToken ct) =>
                (await svc.SendMessageAsync(id, request, ct)).ToOk())
            .Validate<ExpertMessageRequest>();
        expert.MapPost("/requests/{id:guid}/report", async (Guid id, CompleteReviewRequest request, IExpertPanelService svc, CancellationToken ct) =>
                (await svc.CompleteAsync(id, request, ct)).ToOk())
            .Validate<CompleteReviewRequest>()
            .WithSummary("Write the summary and complete the review. The final PDF is built and the client is notified");

        return app;
    }
}
