using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using WinCarePro.Core.Helpers;
using WinCarePro.Core.Interfaces;
using WinCarePro.Core.Models;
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
}
