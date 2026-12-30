using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace Penloop.Infrastructure.Persistence;

public static class DbErrors
{
    /// <summary>True when a UNIQUE index refused the row: somebody else saved the same thing first.</summary>
    public static bool IsDuplicate(this DbUpdateException ex) =>
        ex.InnerException is MySqlException { ErrorCode: MySqlErrorCode.DuplicateKeyEntry };

    /// <summary>True when MySQL cancelled one of two requests that were waiting for each other. Nothing was saved, so it can be sent again.</summary>
    public static bool IsDeadlock(this Exception? ex) =>
        ex is not null && (ex is MySqlException { ErrorCode: MySqlErrorCode.LockDeadlock } || ex.InnerException.IsDeadlock());
}
