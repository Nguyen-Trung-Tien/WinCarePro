using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WinCarePro.Core.Guards;
using WinCarePro.Core.Helpers;
using WinCarePro.Core.Interfaces;
using WinCarePro.Core.Models;
using WinCarePro.Database;
using WinCarePro.Infrastructure.Localization;
using WinCarePro.Infrastructure.Logging;
using WinCarePro.Infrastructure.Security;
using WinCarePro.Infrastructure.Services;
using WinCarePro.Services;
using Xunit;

namespace WinCarePro.Tests;

public class Phase2ContractAndWorkerTests
{
    [Fact]
    public void ErrorCodes_AllCanonicalCodes_MapToLocalizedViAndEnStrings()
    {
        var tm = TranslationManager.Instance;
        AppLanguage originalLang = tm.CurrentLanguage;

        try
        {
            foreach (string code in ErrorCodes.All)
            {
                string key = ErrorCodes.ToI18nKey(code);
                Assert.StartsWith("Err_", key, StringComparison.Ordinal);

                tm.CurrentLanguage = AppLanguage.Vietnamese;
                string viText = tm.GetString(key);
                Assert.False(string.IsNullOrWhiteSpace(viText), $"Missing vi-VN translation for {key}");
                Assert.NotEqual(key, viText);

                tm.CurrentLanguage = AppLanguage.English;
                string enText = tm.GetString(key);
                Assert.False(string.IsNullOrWhiteSpace(enText), $"Missing en-US translation for {key}");
                Assert.NotEqual(key, enText);
            }
        }
        finally
        {
            tm.CurrentLanguage = originalLang;
        }
    }

    [Fact]
    public void OperationResult_FailCode_CapturesCorrelationIdAndErrorCode()
    {
        Assert.Null(CrashLogger.CurrentCorrelationId);

        using (CrashLogger.BeginScope("phase2-cid-789"))
        {
            var result = OperationResult<int>.FailCode(ErrorCodes.IoPathBlocked, "Blocked path test");
            Assert.True(result.IsFailure);
            Assert.Equal(ErrorCodes.IoPathBlocked, result.ErrorCode);
            Assert.Equal("Err_IoPathBlocked", result.I18nKey);
            Assert.Equal("phase2-cid-789", result.CorrelationId);
            Assert.Equal("Blocked path test", result.Details);
        }

        Assert.Null(CrashLogger.CurrentCorrelationId);
    }

    [Fact]
    public void DpapiSecretStore_ProtectAndUnprotect_RoundTripsWithoutPlaintextLeak()
    {
        ISecretStore store = new DpapiSecretStore();
        const string secret = "WinCare_Token_P2_!@#987";

        var protectedResult = store.Protect(secret);
        Assert.True(protectedResult.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(protectedResult.Data));
        Assert.NotEqual(secret, protectedResult.Data);

        var unprotectedResult = store.Unprotect(protectedResult.Data!);
        Assert.True(unprotectedResult.IsSuccess);
        Assert.Equal(secret, unprotectedResult.Data);

        var emptyResult = store.Protect(string.Empty);
        Assert.True(emptyResult.IsFailure);
        Assert.Equal(ErrorCodes.ValidationInvalidInput, emptyResult.ErrorCode);

        var badCipher = store.Unprotect("not-valid-base64!!!");
        Assert.True(badCipher.IsFailure);
        Assert.Equal(ErrorCodes.SecSignatureInvalid, badCipher.ErrorCode);
    }

    [Fact]
    public void SafePathGuard_CanWriteFile_EnforcesTraversalSystemAndSizeGuards()
    {
        var systemTarget = SafePathGuard.CanWriteFile(@"C:\Windows\System32\drivers\etc\hosts");
        Assert.True(systemTarget.IsFailure);
        Assert.Equal(ErrorCodes.IoPathBlocked, systemTarget.ErrorCode);

        var uncTarget = SafePathGuard.CanWriteFile(@"\\server\share\payload.bin");
        Assert.True(uncTarget.IsFailure);
        Assert.Equal(ErrorCodes.IoPathBlocked, uncTarget.ErrorCode);

        string safeTempPath = Path.Combine(Path.GetTempPath(), $"wincare_p2_test_{Guid.NewGuid():N}.tmp");
        var oversized = SafePathGuard.CanWriteFile(safeTempPath, maxBytes: 1024, requiredBytes: 4096);
        Assert.True(oversized.IsFailure);
        Assert.Equal(ErrorCodes.ValidationInvalidInput, oversized.ErrorCode);

        var valid = SafePathGuard.CanWriteFile(safeTempPath, maxBytes: 1024 * 1024, requiredBytes: 256);
        Assert.True(valid.IsSuccess);
    }

    [Fact]
    public async Task BackgroundTaskRunner_EnforcesConcurrencyAndSupportsCleanCancellation()
    {
        using var runner = new BackgroundTaskRunner(maxConcurrency: 2);
        int currentConcurrent = 0;
        int peakConcurrent = 0;
        var reported = new List<BackgroundTaskProgress>();
        var progress = new Progress<BackgroundTaskProgress>(p =>
        {
            lock (reported)
            {
                reported.Add(p);
            }
        });

        var batchResult = await runner.RunBatchAsync(
            new[] { 1, 2, 3, 4, 5 },
            async (item, ct) =>
            {
                int active = Interlocked.Increment(ref currentConcurrent);
                int prevPeak;
                do
                {
                    prevPeak = Volatile.Read(ref peakConcurrent);
                } while (active > prevPeak && Interlocked.CompareExchange(ref peakConcurrent, active, prevPeak) != prevPeak);

                await Task.Delay(30, ct);
                Interlocked.Decrement(ref currentConcurrent);
                return item * 10;
            },
            progress: progress,
            itemLabelSelector: i => $"item-{i}",
            correlationId: "batch-p2");

        Assert.True(batchResult.IsSuccess);
        Assert.Equal(new[] { 10, 20, 30, 40, 50 }, batchResult.Data);
        Assert.InRange(peakConcurrent, 1, 2);
        Assert.Equal(0, runner.ActiveCount);

        using var cts = new CancellationTokenSource();
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var cancelTask = runner.RunAsync<int>(async ct =>
        {
            started.TrySetResult(true);
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
            return 1;
        }, correlationId: "cancel-p2", ct: cts.Token);

        await started.Task;
        cts.Cancel();

        var cancelResult = await cancelTask;
        Assert.Equal(OperationStatus.Cancelled, cancelResult.Status);
        Assert.Equal(ErrorCodes.OpCancelled, cancelResult.ErrorCode);
        Assert.Equal("cancel-p2", cancelResult.CorrelationId);
        Assert.Equal(0, runner.ActiveCount);
        Assert.Null(CrashLogger.CurrentCorrelationId);
    }

    [Fact]
    public void ErrorCodeLocalizationMapper_AllErrorCodes_HaveCompleteViAndEnTranslations()
    {
        Assert.True(ErrorCodes.IsKnownCode(ErrorCodes.IoPathNotFound));
        Assert.True(ErrorCodes.IsKnownCode(ErrorCodes.WingetUnavailable));
        Assert.True(ErrorCodes.IsKnownCode(ErrorCodes.WingetExitNonZero));

        foreach (string code in ErrorCodes.All)
        {
            Assert.True(
                ErrorCodeLocalizationMapper.HasCompleteTranslations(code),
                $"Incomplete vi-VN/en-US translation for error code '{code}'");

            string vi = ErrorCodeLocalizationMapper.ResolveMessage(code, AppLanguage.Vietnamese);
            string en = ErrorCodeLocalizationMapper.ResolveMessage(code, AppLanguage.English);
            Assert.False(string.IsNullOrWhiteSpace(vi));
            Assert.False(string.IsNullOrWhiteSpace(en));
        }
    }

    [Fact]
    public void OperationResult_ErrorDetails_PreservesStructuredMetadata()
    {
        var details = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["exitCode"] = "1603",
            ["packageId"] = "Contoso.App"
        };

        using (CrashLogger.BeginScope("cid-err-details"))
        {
            var result = OperationResult<string>.FailCode(
                ErrorCodes.WingetExitNonZero,
                errorDetails: details);

            Assert.True(result.IsFailure);
            Assert.Equal(ErrorCodes.WingetExitNonZero, result.ErrorCode);
            Assert.Equal("Err_WingetExitNonZero", result.I18nKey);
            Assert.Equal("cid-err-details", result.CorrelationId);
            Assert.NotNull(result.ErrorDetails);
            Assert.Equal("1603", result.ErrorDetails!["exitCode"]);
            Assert.Equal("Contoso.App", result.ErrorDetails["packageId"]);
        }
    }

    [Fact]
    public void ElevationGuard_EnsureElevated_MatchesProcessPrivilegeWithoutThrowing()
    {
        OperationResult result = ElevationGuard.EnsureElevated("SfcScan");
        if (ElevationGuard.IsElevated())
        {
            Assert.True(result.IsSuccess);
            Assert.Equal(OperationStatus.Success, result.Status);
        }
        else
        {
            Assert.True(result.IsFailure);
            Assert.Equal(OperationStatus.RequiresElevation, result.Status);
            Assert.Equal(ErrorCodes.OsPermElevationRequired, result.ErrorCode);
            Assert.Equal("Err_OsPermElevationRequired", result.I18nKey);
            Assert.NotNull(result.ErrorDetails);
            Assert.Equal("SfcScan", result.ErrorDetails!["operation"]);
        }
    }

    [Fact]
    public async Task BackgroundTaskRunner_ThrottlesProgressOnLargeBatch_AndReportsFinalCompletion()
    {
        using var runner = new BackgroundTaskRunner(maxConcurrency: 4);
        int reportCount = 0;
        int maxCompletedSeen = 0;
        var finalReported = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var progress = new Progress<BackgroundTaskProgress>(p =>
        {
            Interlocked.Increment(ref reportCount);
            int prev;
            do
            {
                prev = Volatile.Read(ref maxCompletedSeen);
            } while (p.Completed > prev && Interlocked.CompareExchange(ref maxCompletedSeen, p.Completed, prev) != prev);

            if (p.Completed == p.Total && p.Total == 2000)
            {
                finalReported.TrySetResult(true);
            }
        });

        var items = Enumerable.Range(1, 2000).ToArray();
        var batchResult = await runner.RunBatchAsync(
            items,
            (item, _) => Task.FromResult(item),
            progress: progress,
            progressThrottleInterval: TimeSpan.FromMilliseconds(50));

        Assert.True(batchResult.IsSuccess);
        Assert.Equal(2000, batchResult.Data!.Count);

        await Task.WhenAny(finalReported.Task, Task.Delay(2000));
        Assert.Equal(2000, Volatile.Read(ref maxCompletedSeen));
        Assert.InRange(Volatile.Read(ref reportCount), 1, 500);
    }

    [Fact]
    public async Task ProcessRunner_CancelDuringExecution_KillsProcessTreeCleanly()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ProcessRunner.RunAsync(
                "ping.exe",
                new[] { "-n", "10", "127.0.0.1" },
                TimeSpan.FromSeconds(30),
                cancellationToken: cts.Token));
    }
}

[Collection("Database Tests")]
public class Phase2AuditTrailDatabaseTests
{
    public Phase2AuditTrailDatabaseTests()
    {
        DbManager.InitializeDatabase();
    }

    [Fact]
    public void InsertAuditLog_AppendsImmutableRecordWithBackupMetadata()
    {
        string uniqueCid = $"p2-audit-{Guid.NewGuid():N}";
        string backupPath = @"C:\Users\Test\AppData\Roaming\WinCarePro\Backups\TestBackup_20261209.reg";

        DbManager.InsertAuditLog(
            module: "RegistryBackup",
            action: "BackupKey",
            targetSanitized: @"HKCU\Software\WinCareTest",
            outcome: "SUCCESS",
            privilegeMode: "Standard",
            correlationId: uniqueCid,
            errorCode: null,
            detailsJson: $"{{\"backupPath\":\"{backupPath.Replace("\\", "\\\\")}\"}}");

        var recent = DbManager.GetRecentAuditLogs(20);
        var match = recent.FirstOrDefault(r => string.Equals(r.CorrelationId, uniqueCid, StringComparison.Ordinal));

        Assert.NotNull(match);
        Assert.Equal("RegistryBackup", match!.Module);
        Assert.Equal("BackupKey", match.Action);
        Assert.Equal("SUCCESS", match.Outcome);
        Assert.Equal("Standard", match.PrivilegeMode);
        Assert.Contains("TestBackup_20261209.reg", match.DetailsJson);
    }
}
