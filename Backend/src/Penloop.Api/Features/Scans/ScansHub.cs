using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Penloop.Api.Common;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.Scans;

/// <summary>
/// Live scan updates for the browser. A connection joins its organization's group (and the
/// platform group for admins), and only receives events for those. Clients can't send anything.
/// </summary>
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public sealed class ScansHub(AppDbContext db, HubSessions sessions) : Hub
{
    public const string Path = "/hubs/scans";
    public const string ScanChanged = "scanChanged";
    public const string PlatformGroup = "platform-admins";

    public static string OrgGroup(Guid orgId) => $"org:{orgId}";

    public override async Task OnConnectedAsync()
    {
        if (Guid.TryParse(Context.User?.FindFirst("sub")?.Value, out var userId))
        {
            var orgId = await db.OrgMembers.AsNoTracking()
                .Where(m => m.UserId == userId)
                .Select(m => (Guid?)m.OrgId)
                .FirstOrDefaultAsync(Context.ConnectionAborted);
            if (orgId is { } id)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, OrgGroup(id), Context.ConnectionAborted);
            }
        }

        if (Context.User?.IsInRole(PlatformRoles.PlatformAdmin) == true)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, PlatformGroup, Context.ConnectionAborted);
        }

        if (SessionId is { } sid)
        {
            sessions.Add(sid, Context);
        }

        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        if (SessionId is { } sid)
        {
            sessions.Remove(sid, Context.ConnectionId);
        }
        return base.OnDisconnectedAsync(exception);
    }

    private Guid? SessionId =>
        Guid.TryParse(Context.User?.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sid)?.Value, out var id) ? id : null;
}

public sealed record ScanChangedEvent(Guid ScanId, Guid ProjectId, string Status, string? Stage);

public sealed class SignalRScanNotifier(IHubContext<ScansHub> hub, ILogger<SignalRScanNotifier> logger) : IScanNotifier
{
    public async Task ScanChangedAsync(Guid orgId, Guid projectId, Guid scanId, Domain.Scans.ScanStatus status, Domain.Scans.ScanStage? stage, CancellationToken ct)
    {
        var message = new ScanChangedEvent(scanId, projectId,
            System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(status.ToString()),
            stage is null ? null : System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(stage.Value.ToString()));
        try
        {
            await hub.Clients.Groups(ScansHub.OrgGroup(orgId), ScansHub.PlatformGroup).SendAsync(ScansHub.ScanChanged, message, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The change is saved; a missed live update only means the page refreshes on its next poll.
            logger.LogWarning(ex, "Could not push the update of scan {ScanId}", scanId);
        }
    }
}
