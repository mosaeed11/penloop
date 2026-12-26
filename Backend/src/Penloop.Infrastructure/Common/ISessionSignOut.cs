namespace Penloop.Infrastructure.Common;

/// <summary>
/// Told about sign-in sessions that just ended (logout, password change, suspension, removal from the
/// organization...), so anything still open for them, such as a realtime connection, is closed too.
/// </summary>
public interface ISessionSignOut
{
    void SessionsEnded(IReadOnlyCollection<Guid> sessionIds);
}
