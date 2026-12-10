using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using WinCarePro.Core.Models;
using WinCarePro.Models;

namespace WinCarePro.Core.Contracts;

public interface ISpeedTestEngine
{
    Task<OperationResult<NetworkSpeedTestResult>> RunSpeedTestAsync(
        IProgress<NetworkSpeedTestProgress>? progress = null,
        CancellationToken ct = default);

    Task<OperationResult<IReadOnlyList<NetworkSpeedTestResult>>> GetHistoryAsync(
        int limit = 20,
        CancellationToken ct = default);
}
