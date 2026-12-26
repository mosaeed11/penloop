using Penloop.Api.Common;

namespace Penloop.Api.Features.ExpertReview;

/// <summary>Phase 8: asking for a human expert, from the client's side.</summary>
public static class ExpertReviewEndpoints
{
    public static IEndpointRouteBuilder MapExpertReviewEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1").WithTags("Schedules & expert review").RequireAuthorization(AuthPolicies.OrgMember);

        api.MapPost("/scans/{id:guid}/expert-review", async (Guid id, CreateExpertReviewRequest request, IExpertReviewService reviews, CancellationToken ct) =>
                (await reviews.CreateAsync(id, request, ct)).ToCreated(r => $"/api/v1/expert-reviews/{r.Id}"))
            .RequireAuthorization(AuthPolicies.OrgManager)
            .Validate<CreateExpertReviewRequest>()
            .WithSummary("Ask a human expert to review a completed scan");

        api.MapGet("/expert-reviews", async (Guid? websiteId, IExpertReviewService reviews, CancellationToken ct) =>
                (await reviews.ListAsync(websiteId, ct)).ToOk())
            .WithSummary("The organization's requests, newest first. ?websiteId= for one website");

        api.MapGet("/expert-reviews/{id:guid}", async (Guid id, IExpertReviewService reviews, CancellationToken ct) =>
                (await reviews.GetAsync(id, ct)).ToOk())
            .WithSummary("Status of the review and the conversation with the expert");

        api.MapPost("/expert-reviews/{id:guid}/messages", async (Guid id, ExpertMessageRequest request, IExpertReviewService reviews, CancellationToken ct) =>
                (await reviews.SendMessageAsync(id, request, ct)).ToOk())
            .Validate<ExpertMessageRequest>();

        api.MapPost("/expert-reviews/{id:guid}/cancel", async (Guid id, IExpertReviewService reviews, CancellationToken ct) =>
                (await reviews.CancelAsync(id, ct)).ToNoContent())
            .RequireAuthorization(AuthPolicies.OrgManager)
            .WithSummary("Cancel before the expert starts");

        return app;
    }
}
