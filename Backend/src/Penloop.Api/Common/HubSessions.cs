using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using Penloop.Infrastructure.Common;

namespace Penloop.Api.Common;

/// <summary>
/// Open hub connections by sign-in session. The token is only checked when a connection opens,
/// so when a session ends (logout, suspension, password change...) its connections are aborted here;
/// otherwise a signed-out browser would keep receiving the organization's scan events.
/// </summary>
public sealed class HubSessions : ISessionSignOut
{
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<string, HubCallerContext>> _bySession = new();

    public void Add(Guid sessionId, HubCallerContext connection) =>
        _bySession.GetOrAdd(sessionId, _ => new())[connection.ConnectionId] = connection;

    public void Remove(Guid sessionId, string connectionId)
    {
        if (_bySession.TryGetValue(sessionId, out var connections))
        {
            connections.TryRemove(connectionId, out _);
            if (connections.IsEmpty)
            {
                _bySession.TryRemove(new KeyValuePair<Guid, ConcurrentDictionary<string, HubCallerContext>>(sessionId, connections));
            }
        }
    }

    public int OpenFor(Guid sessionId) => _bySession.TryGetValue(sessionId, out var c) ? c.Count : 0;

    public void SessionsEnded(IReadOnlyCollection<Guid> sessionIds)
    {
        foreach (var id in sessionIds)
        {
            if (_bySession.TryRemove(id, out var connections))
            {
                foreach (var connection in connections.Values)
                {
                    connection.Abort();
                }
            }
        }
    }
}
