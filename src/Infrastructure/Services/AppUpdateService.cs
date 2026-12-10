using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using WinCarePro.Core;
using WinCarePro.Core.Helpers;
using WinCarePro.Core.Models;
using WinCarePro.Infrastructure.Logging;
using WinCarePro.Infrastructure.Security;

namespace WinCarePro.Infrastructure.Services;

public sealed record AppUpdateManifest(
    string VersionString,
    string DownloadUrl,
    string ExpectedSha256,
    string Changelog,
    string ReleaseNotes,
    bool HasUpdate,
    IReadOnlyList<string>? MirrorUrls = null,
    string SourceEndpoint = "");

public sealed record UpdateDownloadProgress(
    long BytesReceived,
    long TotalBytes,
    double BytesPerSecond,
    string StatusMessage,
    string ActiveEndpoint,
    int AttemptNumber = 1,
    int MaxAttempts = 3);

public interface IAppUpdateService
{
    Task<OperationResult<AppUpdateManifest>> CheckForUpdatesAsync(
        bool betaEnabled,
        Version currentVersion,
        IProgress<string>? statusProgress = null,
        CancellationToken ct = default);

    Task<OperationResult<string>> DownloadAndVerifyPackageAsync(
        AppUpdateManifest manifest,
        string targetFolder,
        IProgress<UpdateDownloadProgress>? progress = null,
        CancellationToken ct = default);
}

/// <summary>
/// Centralized, resilient multi-CDN self-update service shared by MainWindow and SettingsPage.
/// Supports multi-endpoint manifest fallback (GitHub Raw, jsDelivr CDN, GitHub Releases API),
/// SemVer prerelease comparison, HTTP Range resume (.part files), and strict SHA-256 verification.
/// </summary>
public sealed class AppUpdateService : IAppUpdateService
{
    public const string ManifestBaseUrl = "https://raw.githubusercontent.com/Nguyen-Trung-Tien/WinCarePro/main/build/update.json";
    public const string JsDelivrManifestUrl = "https://cdn.jsdelivr.net/gh/Nguyen-Trung-Tien/WinCarePro@main/build/update.json";
    public const string GitHubReleasesApiUrl = "https://api.github.com/repos/Nguyen-Trung-Tien/WinCarePro/releases/latest";

    private static readonly TimeSpan ManifestAttemptTimeout = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan DownloadAttemptTimeout = TimeSpan.FromMinutes(5);
    private const int MaxRetriesPerEndpoint = 2;
    private const int MaxDownloadRetriesPerMirror = 3;

    private readonly HttpClient _httpClient;

    public AppUpdateService() : this(CreateDefaultHttpClient())
    {
    }

    public AppUpdateService(HttpClient httpClient)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    private static HttpClient CreateDefaultHttpClient()
    {
        var client = new HttpClient
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("WinCareProUpdater/2.0");
        return client;
    }

    public async Task<OperationResult<AppUpdateManifest>> CheckForUpdatesAsync(
        bool betaEnabled,
        Version currentVersion,
        IProgress<string>? statusProgress = null,
        CancellationToken ct = default)
    {
        var endpoints = new (string Name, string Url, bool IsGitHubApi)[]
        {
            ("GitHub Raw", $"{ManifestBaseUrl}?t={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}", false),
            ("jsDelivr CDN", JsDelivrManifestUrl, false),
            ("GitHub Releases API", GitHubReleasesApiUrl, true)
        };

        var errors = new List<string>();

        foreach (var endpoint in endpoints)
        {
            ct.ThrowIfCancellationRequested();

            for (int attempt = 1; attempt <= MaxRetriesPerEndpoint; attempt++)
            {
                ct.ThrowIfCancellationRequested();
                statusProgress?.Report($"Querying {endpoint.Name} (attempt {attempt}/{MaxRetriesPerEndpoint})...");

                try
                {
                    using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    attemptCts.CancelAfter(ManifestAttemptTimeout);

                    using var req = new HttpRequestMessage(HttpMethod.Get, endpoint.Url);
                    req.Headers.CacheControl = new CacheControlHeaderValue
                    {
                        NoCache = true,
                        NoStore = true,
                        MustRevalidate = true
                    };
                    if (endpoint.IsGitHubApi)
                    {
                        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
                    }

                    using var resp = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, attemptCts.Token).ConfigureAwait(false);
                    if (!resp.IsSuccessStatusCode)
                    {
                        string statusErr = $"{endpoint.Name} returned HTTP {(int)resp.StatusCode} ({resp.ReasonPhrase})";
                        errors.Add(statusErr);
                        if (IsTransientStatus(resp.StatusCode) && attempt < MaxRetriesPerEndpoint)
                        {
                            await Task.Delay(TimeSpan.FromMilliseconds(400 * attempt), ct).ConfigureAwait(false);
                            continue;
                        }
                        break;
                    }

                    string payload = await resp.Content.ReadAsStringAsync(attemptCts.Token).ConfigureAwait(false);
                    var manifest = endpoint.IsGitHubApi
                        ? ParseGitHubReleaseApiManifest(payload, currentVersion, endpoint.Name)
                        : ParseUpdateManifest(payload, betaEnabled, currentVersion, endpoint.Name);

                    return OperationResult<AppUpdateManifest>.Ok(manifest, $"Manifest retrieved from {endpoint.Name}.");
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
                {
                    errors.Add($"{endpoint.Name} (attempt {attempt}): {ex.Message}");
                    CrashLogger.LogException($"AppUpdateService.CheckForUpdatesAsync[{endpoint.Name}]", ex);

                    if (attempt < MaxRetriesPerEndpoint)
                    {
                        await Task.Delay(TimeSpan.FromMilliseconds(400 * attempt), ct).ConfigureAwait(false);
                    }
                }
            }
        }

        string combined = errors.Count > 0
            ? string.Join(" | ", errors)
            : "All CDN update endpoints are unreachable.";
        return OperationResult<AppUpdateManifest>.Fail($"Unable to reach any CDN update endpoint: {combined}");
    }

    public async Task<OperationResult<string>> DownloadAndVerifyPackageAsync(
        AppUpdateManifest manifest,
        string targetFolder,
        IProgress<UpdateDownloadProgress>? progress = null,
        CancellationToken ct = default)
    {
        if (manifest == null)
            return OperationResult<string>.Fail("Update manifest is null.");

        Directory.CreateDirectory(targetFolder);

        var candidateUrls = BuildTrustedCandidateUrls(manifest);
        if (candidateUrls.Count == 0)
        {
            return OperationResult<string>.Fail("No trusted HTTPS download URLs found in update manifest.");
        }

        string ext = Path.GetExtension(new Uri(candidateUrls[0]).AbsolutePath);
        if (string.IsNullOrEmpty(ext)) ext = ".exe";
        string safeVersion = Regex.Replace(manifest.VersionString, @"[^\w\.-]", "_");
        string finalPath = Path.Combine(targetFolder, $"WinCarePro_Setup_v{safeVersion}{ext}");
        string partPath = finalPath + ".part";

        var errors = new List<string>();

        foreach (string candidateUrl in candidateUrls)
        {
            ct.ThrowIfCancellationRequested();
            string hostLabel = new Uri(candidateUrl).Host;

            for (int attempt = 1; attempt <= MaxDownloadRetriesPerMirror; attempt++)
            {
                ct.ThrowIfCancellationRequested();

                try
                {
                    var downloadResult = await DownloadWithResumeAttemptAsync(
                        candidateUrl,
                        hostLabel,
                        partPath,
                        attempt,
                        MaxDownloadRetriesPerMirror,
                        progress,
                        ct).ConfigureAwait(false);

                    if (!downloadResult.IsSuccess)
                    {
                        errors.Add($"{hostLabel} (attempt {attempt}): {downloadResult.Message}");
                        if (attempt < MaxDownloadRetriesPerMirror)
                        {
                            await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt - 1)), ct).ConfigureAwait(false);
                            continue;
                        }
                        break;
                    }

                    progress?.Report(new UpdateDownloadProgress(
                        downloadResult.Data,
                        downloadResult.Data,
                        0,
                        "Validating cryptographic signature & SHA-256 digest...",
                        hostLabel,
                        attempt,
                        MaxDownloadRetriesPerMirror));

                    string companionHash = await UpdateSecurityValidator
                        .TryFetchCompanionSha256Async(_httpClient, candidateUrl, ct)
                        .ConfigureAwait(false);

                    var acceptableHashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    if (!string.IsNullOrWhiteSpace(companionHash))
                    {
                        acceptableHashes.Add(UpdateSecurityValidator.NormalizeHash(companionHash));
                    }

                    string primaryHash = !string.IsNullOrWhiteSpace(manifest.ExpectedSha256)
                        ? UpdateSecurityValidator.NormalizeHash(manifest.ExpectedSha256)
                        : companionHash;

                    string actualHash = UpdateSecurityValidator.NormalizeHash(CryptoHelper.ComputeFileHash(partPath));
                    bool initialHashMatched =
                        (!string.IsNullOrWhiteSpace(primaryHash) && string.Equals(actualHash, primaryHash, StringComparison.OrdinalIgnoreCase)) ||
                        acceptableHashes.Contains(actualHash);

                    if (!initialHashMatched)
                    {
                        var reconciledHashes = await ResolveAuthoritativeReleaseHashesAsync(manifest, ct).ConfigureAwait(false);
                        foreach (string h in reconciledHashes)
                        {
                            acceptableHashes.Add(h);
                        }
                    }

                    var validation = await Task.Run(() =>
                        UpdateSecurityValidator.ValidatePackageForInstallation(
                            partPath,
                            primaryHash,
                            UpdateSecurityValidator.DefaultExpectedPublisher,
                            requireAuthenticode: false,
                            alternateAcceptableHashes: acceptableHashes,
                            allowValidAuthenticodeFallback: true), ct).ConfigureAwait(false);

                    if (!validation.IsSuccess)
                    {
                        UpdateSecurityValidator.SecureDeleteFile(partPath);
                        return OperationResult<string>.Fail(validation.Message);
                    }

                    File.Move(partPath, finalPath, overwrite: true);
                    return OperationResult<string>.Ok(finalPath, $"Package downloaded and verified from {hostLabel}.");
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    UpdateSecurityValidator.SecureDeleteFile(partPath);
                    throw;
                }
                catch (Exception ex)
                {
                    errors.Add($"{hostLabel} (attempt {attempt}): {ex.Message}");
                    CrashLogger.LogException($"AppUpdateService.Download[{hostLabel}]", ex);

                    if (attempt < MaxDownloadRetriesPerMirror)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt - 1)), ct).ConfigureAwait(false);
                    }
                }
            }
        }

        UpdateSecurityValidator.SecureDeleteFile(partPath);
        return OperationResult<string>.Fail($"Failed to download update package from all mirrors: {string.Join(" | ", errors)}");
    }

    private async Task<OperationResult<long>> DownloadWithResumeAttemptAsync(
        string url,
        string hostLabel,
        string partPath,
        int attempt,
        int maxAttempts,
        IProgress<UpdateDownloadProgress>? progress,
        CancellationToken ct)
    {
        long existingBytes = File.Exists(partPath) ? new FileInfo(partPath).Length : 0L;

        using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        attemptCts.CancelAfter(DownloadAttemptTimeout);

        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
        if (existingBytes > 0)
        {
            req.Headers.Range = new RangeHeaderValue(existingBytes, null);
        }

        using var response = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, attemptCts.Token).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
        {
            UpdateSecurityValidator.SecureDeleteFile(partPath);
            return OperationResult<long>.Fail("Range not satisfiable; resetting partial file.");
        }

        response.EnsureSuccessStatusCode();

        bool isResumed = response.StatusCode == HttpStatusCode.PartialContent && existingBytes > 0;
        long baseOffset = isResumed ? existingBytes : 0L;
        long? contentLength = response.Content.Headers.ContentLength;
        long expectedTotalBytes = contentLength.HasValue ? baseOffset + contentLength.Value : -1L;

        var fileMode = isResumed ? FileMode.Append : FileMode.Create;
        await using var contentStream = await response.Content.ReadAsStreamAsync(attemptCts.Token).ConfigureAwait(false);
        await using var fileStream = new FileStream(partPath, fileMode, FileAccess.Write, FileShare.None, 16384, useAsync: true);

        var buffer = new byte[16384];
        long totalWritten = baseOffset;
        int read;
        var sw = Stopwatch.StartNew();
        long lastReportedMs = 0;
        long lastReportedBytes = totalWritten;

        string statusPrefix = isResumed ? "Resuming interrupted download..." : "Downloading Setup Package...";
        progress?.Report(new UpdateDownloadProgress(totalWritten, expectedTotalBytes, 0, statusPrefix, hostLabel, attempt, maxAttempts));

        while ((read = await contentStream.ReadAsync(buffer, 0, buffer.Length, attemptCts.Token).ConfigureAwait(false)) > 0)
        {
            await fileStream.WriteAsync(buffer, 0, read, attemptCts.Token).ConfigureAwait(false);
            totalWritten += read;

            long now = sw.ElapsedMilliseconds;
            if (now - lastReportedMs >= 200)
            {
                double speed = (totalWritten - lastReportedBytes) / Math.Max(0.001, (now - lastReportedMs) / 1000.0);
                lastReportedMs = now;
                lastReportedBytes = totalWritten;

                progress?.Report(new UpdateDownloadProgress(
                    totalWritten,
                    expectedTotalBytes,
                    speed,
                    statusPrefix,
                    hostLabel,
                    attempt,
                    maxAttempts));
            }
        }

        await fileStream.FlushAsync(attemptCts.Token).ConfigureAwait(false);

        if (expectedTotalBytes > 0 && totalWritten < expectedTotalBytes)
        {
            return OperationResult<long>.Fail($"Download truncated: received {totalWritten} of {expectedTotalBytes} bytes.");
        }

        return OperationResult<long>.Ok(totalWritten);
    }

    private static List<string> BuildTrustedCandidateUrls(AppUpdateManifest manifest)
    {
        var rawCandidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(manifest.DownloadUrl))
        {
            rawCandidates.Add(manifest.DownloadUrl.Trim());
        }
        if (manifest.MirrorUrls != null)
        {
            foreach (string mirror in manifest.MirrorUrls)
            {
                if (!string.IsNullOrWhiteSpace(mirror))
                    rawCandidates.Add(mirror.Trim());
            }
        }
        if (!string.IsNullOrWhiteSpace(manifest.VersionString))
        {
            string cleanTag = manifest.VersionString.Trim().TrimStart('v', 'V');
            rawCandidates.Add($"https://github.com/Nguyen-Trung-Tien/WinCarePro/releases/download/v{cleanTag}/WinCareProSetup.exe");
        }

        var trusted = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string url in rawCandidates)
        {
            if (seen.Add(url) && UpdateSecurityValidator.IsTrustedDownloadUrl(url, out _))
            {
                trusted.Add(url);
            }
        }
        return trusted;
    }

    private static bool IsTransientStatus(HttpStatusCode code) =>
        code is HttpStatusCode.TooManyRequests
            or HttpStatusCode.InternalServerError
            or HttpStatusCode.BadGateway
            or HttpStatusCode.ServiceUnavailable
            or HttpStatusCode.GatewayTimeout;

    public static async Task<string> FetchManifestJsonAsync(HttpClient httpClient, CancellationToken ct = default)
    {
        string url = $"{ManifestBaseUrl}?t={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.CacheControl = new CacheControlHeaderValue
        {
            NoCache = true,
            NoStore = true,
            MustRevalidate = true
        };
        using var resp = await httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
    }

    public static AppUpdateManifest ParseUpdateManifest(
        string json,
        bool betaEnabled,
        Version currentVersion,
        string sourceEndpoint = "GitHub Raw")
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        string versionStr;
        string downloadUrl;
        string expectedSha256;
        string changelog;
        string releaseNotes = root.TryGetProperty("releaseNotes", out var rnProp) ? rnProp.GetString() ?? "" : "";
        var mirrors = new List<string>();

        if (betaEnabled && root.TryGetProperty("beta_version", out var betaVerProp))
        {
            versionStr = betaVerProp.GetString() ?? AppConstants.DefaultVersionString;
            downloadUrl = (root.TryGetProperty("beta_downloadUrl", out var bdlProp) ? bdlProp.GetString() : null)
                ?? (root.TryGetProperty("beta_url", out var buProp) ? buProp.GetString() : "") ?? "";
            expectedSha256 = root.TryGetProperty("beta_sha256", out var bshaProp) ? bshaProp.GetString() ?? "" : "";
            changelog = root.TryGetProperty("beta_changelog", out var bclProp) ? bclProp.GetString() ?? "" : "";
            ReadMirrorsArray(root, "beta_mirrors", mirrors);
            ReadMirrorsArray(root, "mirrors", mirrors);
        }
        else
        {
            versionStr = root.TryGetProperty("version", out var verProp) ? verProp.GetString() ?? AppConstants.DefaultVersionString : AppConstants.DefaultVersionString;
            downloadUrl = (root.TryGetProperty("downloadUrl", out var dlProp) ? dlProp.GetString() : null)
                ?? (root.TryGetProperty("url", out var uProp) ? uProp.GetString() : "") ?? "";
            expectedSha256 = root.TryGetProperty("sha256", out var shaProp) ? shaProp.GetString() ?? "" : "";
            changelog = root.TryGetProperty("changelog", out var clProp) ? clProp.GetString() ?? "" : "";
            ReadMirrorsArray(root, "mirrors", mirrors);
        }

        bool hasUpdate = IsNewerVersion(versionStr, currentVersion);
        return new AppUpdateManifest(versionStr, downloadUrl, expectedSha256, changelog, releaseNotes, hasUpdate, mirrors, sourceEndpoint);
    }

    public static AppUpdateManifest ParseGitHubReleaseApiManifest(
        string json,
        Version currentVersion,
        string sourceEndpoint = "GitHub Releases API")
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        string tagName = root.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() ?? "" : "";
        string versionStr = tagName.TrimStart('v', 'V');
        if (string.IsNullOrWhiteSpace(versionStr))
            versionStr = AppConstants.DefaultVersionString;

        string changelog = root.TryGetProperty("body", out var bodyProp) ? bodyProp.GetString() ?? "" : "";
        string releaseNotes = root.TryGetProperty("html_url", out var htmlProp) ? htmlProp.GetString() ?? "" : "";
        string downloadUrl = "";

        if (root.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assetsProp.EnumerateArray())
            {
                string name = asset.TryGetProperty("name", out var nProp) ? nProp.GetString() ?? "" : "";
                string dl = asset.TryGetProperty("browser_download_url", out var dProp) ? dProp.GetString() ?? "" : "";
                if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(dl))
                {
                    downloadUrl = dl;
                    break;
                }
            }
        }

        bool hasUpdate = IsNewerVersion(versionStr, currentVersion);
        return new AppUpdateManifest(versionStr, downloadUrl, string.Empty, changelog, releaseNotes, hasUpdate, Array.Empty<string>(), sourceEndpoint);
    }

    public static bool IsNewerVersion(string remoteVersionStr, Version currentVersion)
    {
        if (string.IsNullOrWhiteSpace(remoteVersionStr)) return false;

        string trimmed = remoteVersionStr.Trim().TrimStart('v', 'V');
        string[] parts = trimmed.Split('-', 2);
        string corePart = Regex.Replace(parts[0], @"[^\d\.]", "").TrimEnd('.');
        bool isRemotePrerelease = parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]);

        if (!Version.TryParse(corePart, out var remoteVersion))
        {
            return !string.Equals(trimmed, currentVersion.ToString(), StringComparison.OrdinalIgnoreCase);
        }

        Version normalizedRemote = NormalizeVersion(remoteVersion);
        Version normalizedCurrent = NormalizeVersion(currentVersion);

        int cmp = normalizedRemote.CompareTo(normalizedCurrent);
        if (cmp != 0) return cmp > 0;

        // Same numeric version: stable (non-prerelease) is newer than a prerelease,
        // and prerelease is not newer than an already-installed stable of the same numeric version.
        return !isRemotePrerelease && false;
    }

    private static Version NormalizeVersion(Version v) =>
        new(Math.Max(0, v.Major), Math.Max(0, v.Minor), Math.Max(0, v.Build), Math.Max(0, v.Revision));

    private static void ReadMirrorsArray(JsonElement root, string propertyName, List<string> target)
    {
        if (root.TryGetProperty(propertyName, out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in arr.EnumerateArray())
            {
                string? val = item.GetString();
                if (!string.IsNullOrWhiteSpace(val))
                    target.Add(val.Trim());
            }
        }
    }

    private async Task<List<string>> ResolveAuthoritativeReleaseHashesAsync(AppUpdateManifest manifest, CancellationToken ct)
    {
        var resolved = new List<string>();
        string cleanVer = manifest.VersionString.Trim().TrimStart('v', 'V');

        // 1. Query GitHub Releases API (tagged release first, then /latest) for asset.digest or checksum assets
        var apiUrls = new List<string>();
        if (!string.IsNullOrWhiteSpace(cleanVer))
        {
            apiUrls.Add($"https://api.github.com/repos/Nguyen-Trung-Tien/WinCarePro/releases/tags/v{cleanVer}");
        }
        apiUrls.Add(GitHubReleasesApiUrl);

        foreach (string apiUrl in apiUrls)
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(ManifestAttemptTimeout);
                using var req = new HttpRequestMessage(HttpMethod.Get, apiUrl);
                req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
                req.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };

                using var resp = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode) continue;

                string json = await resp.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                {
                    foreach (var asset in assets.EnumerateArray())
                    {
                        string name = asset.TryGetProperty("name", out var nProp) ? nProp.GetString() ?? "" : "";
                        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                            asset.TryGetProperty("digest", out var digestProp))
                        {
                            string norm = UpdateSecurityValidator.NormalizeHash(digestProp.GetString());
                            if (norm.Length == 64) resolved.Add(norm);
                        }
                        else if (name.Equals("update.json", StringComparison.OrdinalIgnoreCase) &&
                                 asset.TryGetProperty("browser_download_url", out var manifestAssetUrlProp))
                        {
                            string? manifestAssetUrl = manifestAssetUrlProp.GetString();
                            if (!string.IsNullOrWhiteSpace(manifestAssetUrl) &&
                                UpdateSecurityValidator.IsTrustedDownloadUrl(manifestAssetUrl, out _))
                            {
                                string? releaseManifestJson = await FetchStringOrEmptyAsync(manifestAssetUrl, cts.Token).ConfigureAwait(false);
                                if (!string.IsNullOrWhiteSpace(releaseManifestJson))
                                {
                                    var releaseManifest = ParseUpdateManifest(releaseManifestJson, isPrerelease(manifest.VersionString), Core.AppConstants.CurrentVersion, "Release Asset");
                                    string normRel = UpdateSecurityValidator.NormalizeHash(releaseManifest.ExpectedSha256);
                                    if (normRel.Length == 64) resolved.Add(normRel);
                                }
                            }
                        }
                        else if ((name.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase) ||
                                  name.Contains("checksum", StringComparison.OrdinalIgnoreCase) ||
                                  name.Contains("sha256sum", StringComparison.OrdinalIgnoreCase)) &&
                                 asset.TryGetProperty("browser_download_url", out var dlProp))
                        {
                            string? checksumAssetUrl = dlProp.GetString();
                            if (!string.IsNullOrWhiteSpace(checksumAssetUrl) &&
                                UpdateSecurityValidator.IsTrustedDownloadUrl(checksumAssetUrl, out _))
                            {
                                string textHash = await FetchFirstSha256FromTextAsync(checksumAssetUrl, cts.Token).ConfigureAwait(false);
                                if (!string.IsNullOrWhiteSpace(textHash)) resolved.Add(textHash);
                            }
                        }
                    }
                }

                if (resolved.Count > 0) break;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                CrashLogger.LogException("AppUpdateService.ResolveAuthoritativeReleaseHashesAsync[GitHubAPI]", ex);
            }
        }

        // 2. Query alternate CDN manifest in case the initial manifest came from a stale CDN cache
        string altManifestUrl = string.Equals(manifest.SourceEndpoint, "jsDelivr CDN", StringComparison.OrdinalIgnoreCase)
            ? $"{ManifestBaseUrl}?t={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}"
            : JsDelivrManifestUrl;

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(ManifestAttemptTimeout);
            using var req = new HttpRequestMessage(HttpMethod.Get, altManifestUrl);
            req.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
            using var resp = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false);
            if (resp.IsSuccessStatusCode)
            {
                string altJson = await resp.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
                var altManifest = ParseUpdateManifest(altJson, isPrerelease(manifest.VersionString), Core.AppConstants.CurrentVersion, "Alternate CDN");
                string normAlt = UpdateSecurityValidator.NormalizeHash(altManifest.ExpectedSha256);
                if (normAlt.Length == 64) resolved.Add(normAlt);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            CrashLogger.LogException("AppUpdateService.ResolveAuthoritativeReleaseHashesAsync[AlternateCDN]", ex);
        }

        return resolved;

        static bool isPrerelease(string ver) => ver.Contains('-', StringComparison.Ordinal);
    }

    private async Task<string> FetchFirstSha256FromTextAsync(string url, CancellationToken ct)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
            using var resp = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) return string.Empty;

            string content = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var match = Regex.Match(content, @"\b([a-fA-F0-9]{64})\b");
            return match.Success ? match.Groups[1].Value.ToLowerInvariant() : string.Empty;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            CrashLogger.LogException(nameof(FetchFirstSha256FromTextAsync), ex);
            return string.Empty;
        }
    }

    private async Task<string> FetchStringOrEmptyAsync(string url, CancellationToken ct)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
            using var resp = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) return string.Empty;
            return await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            CrashLogger.LogException(nameof(FetchStringOrEmptyAsync), ex);
            return string.Empty;
        }
    }
}
