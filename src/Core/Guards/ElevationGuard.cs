using System;
using System.Collections.Generic;
using WinCarePro.Core.Helpers;
using WinCarePro.Core.Models;

namespace WinCarePro.Core.Guards;

/// <summary>
/// On-demand UAC privilege guard. Checks whether the current process is elevated
/// before executing Tier B administrative actions and returns a structured
/// <see cref="OperationStatus.RequiresElevation"/> result instead of throwing
/// <see cref="UnauthorizedAccessException"/>.
/// </summary>
public static class ElevationGuard
{
    /// <summary>
    /// Returns true if the current process is running with Administrator privileges.
    /// </summary>
    public static bool IsElevated() => ProcessRunner.IsRunningAsAdministrator();

    /// <summary>
    /// Verifies Administrator privileges for a privileged operation.
    /// Returns <see cref="OperationStatus.RequiresElevation"/> with
    /// <see cref="ErrorCodes.OsPermElevationRequired"/> when running as a standard user.
    /// </summary>
    public static OperationResult EnsureElevated(string? operationName = null)
    {
        if (IsElevated())
        {
            return OperationResult.Ok();
        }

        IReadOnlyDictionary<string, string>? details = string.IsNullOrWhiteSpace(operationName)
            ? null
            : new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["operation"] = operationName.Trim()
            };

        return OperationResult.ElevationRequired(errorDetails: details);
    }

    /// <summary>
    /// Typed variant of <see cref="EnsureElevated(string?)"/>.
    /// </summary>
    public static OperationResult<T> EnsureElevated<T>(string? operationName = null)
    {
        if (IsElevated())
        {
            return OperationResult<T>.Ok(default!);
        }

        IReadOnlyDictionary<string, string>? details = string.IsNullOrWhiteSpace(operationName)
            ? null
            : new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["operation"] = operationName.Trim()
            };

        return OperationResult<T>.ElevationRequired(errorDetails: details);
    }
}
