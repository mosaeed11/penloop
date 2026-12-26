namespace Penloop.Api.Features.ExpertReview;

/// <summary>Asking a human expert for a review, from the client's side.</summary>
public static class ExpertReviewFeature
{
    public static IServiceCollection AddExpertReviewFeature(this IServiceCollection services)
    {
        services.AddScoped<IExpertReviewService, ExpertReviewService>();

        return services;
    }

    public static void MapExpertReviewFeature(this IEndpointRouteBuilder app)
    {
        app.MapExpertReviewEndpoints();
    }
}
