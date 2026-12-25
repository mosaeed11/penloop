using DnC.Api.Common;
using DnC.Application.Admin;
using DnC.Application.Common;
using DnC.Application.Workflow;
using DnC.Domain.ExpertReviews;
using DnC.Domain.Scans;

namespace DnC.Api.Endpoints;

/// <summary>Phase 9: the platform admin panel. Phase 10: the expert panel.</summary>
public static class AdminEndpoints
{
    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/admin").WithTags("Admin").RequireAuthorization(AuthPolicies.PlatformAdmin);

        admin.MapGet("/overview", async (IAdminService svc, CancellationToken ct) => Results.Ok(await svc.OverviewAsync(ct)))
            .WithSummary("Workers, queue, failures and waiting expert requests at a glance");

        // workers
        admin.MapGet("/workers", async (IAdminService svc, CancellationToken ct) => Results.Ok(await svc.WorkersAsync(ct)))
            .WithSummary("Workers with online/offline state from their heartbeats");
        admin.MapGet("/workers/{id:guid}", async (Guid id, IAdminService svc, CancellationToken ct) => (await svc.WorkerAsync(id, ct)).ToOk());
        admin.MapPost("/workers", async (RegisterWorkerRequest request, IAdminService svc, CancellationToken ct) =>
                (await svc.RegisterWorkerAsync(request, ct)).ToCreated(w => $"/api/admin/workers/{w.WorkerId}"))
            .Validate<RegisterWorkerRequest>()
            .WithSummary("Register a worker. The API key is in this response only");
        admin.MapPost("/workers/{id:guid}/rotate-key", async (Guid id, IAdminService svc, CancellationToken ct) =>
                (await svc.RotateWorkerKeyAsync(id, ct)).ToOk())
            .WithSummary("Issue a new key; the old one stops working at once");
        admin.MapPost("/workers/{id:guid}/actions", async (Guid id, WorkerActionRequest request, IAdminService svc, CancellationToken ct) =>
                (await svc.WorkerActionAsync(id, request, ct)).ToOk())
            .Validate<WorkerActionRequest>()
            .WithSummary("stop_scan, restart_worker, disable_worker or enable_worker. A fixed list: no free-text commands");

        // scans and users
        admin.MapGet("/scans", async (EnumQuery<ScanStatus>? status, Guid? orgId, Guid? workerId, int? page, int? pageSize, IAdminService svc, CancellationToken ct) =>
                Results.Ok(await svc.ScansAsync(new AdminScanQuery(status?.Value, orgId, workerId, page, pageSize), ct)))
            .WithSummary("Scans of every organization");
        admin.MapGet("/users", async (string? search, string? role, bool? suspended, int? page, int? pageSize, IAdminService svc, CancellationToken ct) =>
            Results.Ok(await svc.UsersAsync(new AdminUserQuery(search, role, suspended, page, pageSize), ct)));
        admin.MapPatch("/users/{id:guid}", async (Guid id, UpdateUserRequest request, IAdminService svc, CancellationToken ct) =>
                (await svc.UpdateUserAsync(id, request, ct)).ToOk())
            .Validate<UpdateUserRequest>()
            .WithSummary("Set platform roles or suspend. Either signs the user out everywhere");

        // methodology
        admin.MapGet("/methodology", async (IMethodologyAdminService svc, CancellationToken ct) => Results.Ok(await svc.VersionsAsync(ct)));
        admin.MapGet("/methodology/{id:guid}", async (Guid id, IMethodologyAdminService svc, CancellationToken ct) => (await svc.VersionAsync(id, ct)).ToOk());
        admin.MapPost("/methodology", async (CreateMethodologyVersionRequest request, IMethodologyAdminService svc, CancellationToken ct) =>
                (await svc.CreateVersionAsync(request, ct)).ToCreated(v => $"/api/admin/methodology/{v.Id}"))
            .Validate<CreateMethodologyVersionRequest>()
            .WithSummary("Start a draft version, optionally copying the tests of an earlier one");
        admin.MapPost("/methodology/{id:guid}/release", async (Guid id, IMethodologyAdminService svc, CancellationToken ct) =>
                (await svc.ReleaseAsync(id, ct)).ToOk())
            .WithSummary("Freeze the version. New scans use it from now on");
        admin.MapPost("/methodology/{id:guid}/tests", async (Guid id, MethodologyTestRequest request, IMethodologyAdminService svc, CancellationToken ct) =>
                (await svc.AddTestAsync(id, request, ct)).ToOk())
            .Validate<MethodologyTestRequest>();
        admin.MapPatch("/methodology/tests/{id:guid}", async (Guid id, MethodologyTestRequest request, IMethodologyAdminService svc, CancellationToken ct) =>
                (await svc.UpdateTestAsync(id, request, ct)).ToOk())
            .Validate<MethodologyTestRequest>();
        admin.MapDelete("/methodology/{id:guid}", async (Guid id, IMethodologyAdminService svc, CancellationToken ct) =>
                (await svc.DeleteDraftAsync(id, ct)).ToNoContent())
            .WithSummary("Discard a draft. A released version can't be deleted");
        admin.MapDelete("/methodology/tests/{id:guid}", async (Guid id, IMethodologyAdminService svc, CancellationToken ct) =>
            (await svc.DeleteTestAsync(id, ct)).ToNoContent());

        // expert requests
        admin.MapGet("/expert-requests", async (EnumQuery<ExpertRequestStatus>? status, int? page, int? pageSize, IAdminService svc, CancellationToken ct) =>
            Results.Ok(await svc.ExpertRequestsAsync(status?.Value, new PageQuery(page, pageSize), ct)));
        admin.MapGet("/expert-requests/{id:guid}", async (Guid id, IAdminService svc, CancellationToken ct) => (await svc.ExpertRequestAsync(id, ct)).ToOk());
        admin.MapPost("/expert-requests/{id:guid}/assign", async (Guid id, AssignExpertRequest request, IAdminService svc, CancellationToken ct) =>
                (await svc.AssignExpertAsync(id, request, ct)).ToOk())
            .Validate<AssignExpertRequest>()
            .WithSummary("Hand the request to an expert (again, until the review starts)");

        // audit
        admin.MapGet("/audit", async (Guid? orgId, Guid? actorId, string? action, Guid? targetId, DateTimeOffset? from, DateTimeOffset? to,
                int? page, int? pageSize, IAdminService svc, CancellationToken ct) =>
                Results.Ok(await svc.AuditLogAsync(new AuditQuery(orgId, actorId, action, targetId, from, to, page, pageSize), ct)))
            .WithSummary("Read only. The table refuses UPDATE and DELETE");

        // ---------- expert panel ----------
        var expert = app.MapGroup("/api/expert").WithTags("Expert").RequireAuthorization(AuthPolicies.Expert);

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
