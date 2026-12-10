using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WinCarePro.Core.Models;
using WinCarePro.Infrastructure.Logging;

namespace WinCarePro.Engines;

public sealed record DiskFolderEntry(string Name, string FullPath, long SizeBytes, double Percentage);

public sealed record DiskAnalysisResult(
    string DriveRoot,
    long TotalBytes,
    long FreeBytes,
    long UsedBytes,
    IReadOnlyList<DiskFolderEntry> TopFolders);

public sealed class DiskAnalyzerEngine
{
    public async Task<OperationResult<DiskAnalysisResult>> AnalyzeDriveAsync(string rootPath = "C:\\", CancellationToken ct = default)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(rootPath)) rootPath = "C:\\";
            string normalizedRoot = Path.GetPathRoot(rootPath) ?? "C:\\";

            return await Task.Run(() =>
            {
                var drive = new DriveInfo(normalizedRoot);
                if (!drive.IsReady)
                {
                    return OperationResult<DiskAnalysisResult>.Fail($"Drive {normalizedRoot} is not ready.", ErrorCodes.IoPathNotFound);
                }

                long total = drive.TotalSize;
                long free = drive.AvailableFreeSpace;
                long used = Math.Max(0, total - free);

                var folders = new List<DiskFolderEntry>();
                var dirInfo = new DirectoryInfo(normalizedRoot);
                var enumOptions = new EnumerationOptions
                {
                    IgnoreInaccessible = true,
                    AttributesToSkip = FileAttributes.ReparsePoint
                };

                foreach (var sub in dirInfo.EnumerateDirectories("*", enumOptions))
                {
                    ct.ThrowIfCancellationRequested();
                    if ((sub.Attributes & FileAttributes.ReparsePoint) != 0) continue;

                    try
                    {
                        long size = CalculateDirectorySizeSafe(sub, depth: 0, maxDepth: 3, ct);
                        double pct = used > 0 ? Math.Round((double)size / used * 100.0, 1) : 0;
                        folders.Add(new DiskFolderEntry(sub.Name, sub.FullName, size, pct));
                    }
                    catch (UnauthorizedAccessException) { /* Skip inaccessible root folder */ }
                    catch (IOException) { /* Skip transient I/O locked folder */ }
                }

                var top = folders.OrderByDescending(f => f.SizeBytes).Take(25).ToList();
                return OperationResult<DiskAnalysisResult>.Ok(new DiskAnalysisResult(normalizedRoot, total, free, used, top));
            }, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return OperationResult<DiskAnalysisResult>.Fail("Disk analysis cancelled.", ErrorCodes.OpCancelled);
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("DiskAnalyzerEngine.AnalyzeDriveAsync", ex);
            return OperationResult<DiskAnalysisResult>.Fail(ex.Message, ErrorCodes.InternalUnexpected);
        }
    }

    public static long CalculateDirectorySizeSafe(DirectoryInfo dir, int depth, int maxDepth, CancellationToken ct)
    {
        if ((dir.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            return 0;
        }

        long total = 0;
        var enumOptions = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint
        };

        try
        {
            foreach (var file in dir.EnumerateFiles("*", enumOptions))
            {
                ct.ThrowIfCancellationRequested();
                if ((file.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                try
                {
                    total += file.Length;
                }
                catch (UnauthorizedAccessException) { /* Skip locked/unreadable file */ }
                catch (IOException) { /* Skip transient I/O file */ }
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (UnauthorizedAccessException) { /* Skip inaccessible file list */ }
        catch (IOException) { /* Skip transient I/O error */ }

        if (depth < maxDepth)
        {
            try
            {
                foreach (var sub in dir.EnumerateDirectories("*", enumOptions))
                {
                    ct.ThrowIfCancellationRequested();
                    if ((sub.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    total += CalculateDirectorySizeSafe(sub, depth + 1, maxDepth, ct);
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (UnauthorizedAccessException) { /* Skip inaccessible subdirectory */ }
            catch (IOException) { /* Skip transient I/O error */ }
        }

        return total;
    }
}
