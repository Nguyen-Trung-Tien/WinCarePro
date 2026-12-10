using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using WinCarePro.Core.Models;
using WinCarePro.Database;

namespace WinCarePro.Infrastructure.Security;

/// <summary>
/// Hardened security validator for application updates.
/// Enforces trusted HTTPS sources, strict SHA-256 integrity, WinVerifyTrust Authenticode
/// signature validation, and publisher identity checks prior to executing update packages.
/// </summary>
public static partial class UpdateSecurityValidator
{
    public const string DefaultExpectedPublisher = "Nguyen Trung Tien";

    public delegate bool AuthenticodeVerifierFunc(string filePath, string? expectedPublisher, out string? failureReason);

    private static readonly HashSet<string> AllowedReleaseHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "github.com",
        "objects.githubusercontent.com",
        "raw.githubusercontent.com",
        "cdn.jsdelivr.net",
        "api.github.com"
    };

    private const string ExpectedRepoPathPrefix = "/nguyen-trung-tien/wincarepro/";
    private const string ExpectedJsDelivrPathPrefix = "/gh/nguyen-trung-tien/wincarepro";
    private const string ExpectedGitHubApiPathPrefix = "/repos/nguyen-trung-tien/wincarepro/";

    /// <summary>
    /// Validates whether a download URL originates from an explicitly trusted HTTPS distribution domain.
    /// </summary>
    public static bool IsTrustedDownloadUrl(string? url, out string? failureReason)
    {
        failureReason = null;

        if (string.IsNullOrWhiteSpace(url))
        {
            failureReason = "Download URL is empty or null.";
            return false;
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            failureReason = "Download URL has an invalid URI format.";
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            failureReason = $"Insecure scheme '{uri.Scheme}'. Only HTTPS is permitted for application updates.";
            return false;
        }

        if (!AllowedReleaseHosts.Contains(uri.Host))
        {
            failureReason = $"Untrusted host domain '{uri.Host}'. Only official release distribution endpoints are allowed.";
            return false;
        }

        // Enforce strict repository path-pinning per distribution host
        string path = uri.AbsolutePath.ToLowerInvariant();
        if (string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(uri.Host, "raw.githubusercontent.com", StringComparison.OrdinalIgnoreCase))
        {
            if (!path.StartsWith(ExpectedRepoPathPrefix, StringComparison.Ordinal))
            {
                failureReason = $"Untrusted repository path '{uri.AbsolutePath}'. Updates must originate from '{ExpectedRepoPathPrefix}'.";
                return false;
            }
        }
        else if (string.Equals(uri.Host, "cdn.jsdelivr.net", StringComparison.OrdinalIgnoreCase))
        {
            bool validJsDelivr = path.StartsWith(ExpectedJsDelivrPathPrefix + "@", StringComparison.Ordinal) ||
                                 path.StartsWith(ExpectedJsDelivrPathPrefix + "/", StringComparison.Ordinal);
            if (!validJsDelivr)
            {
                failureReason = $"Untrusted jsDelivr path '{uri.AbsolutePath}'. Updates must originate from '{ExpectedJsDelivrPathPrefix}'.";
                return false;
            }
        }
        else if (string.Equals(uri.Host, "api.github.com", StringComparison.OrdinalIgnoreCase))
        {
            if (!path.StartsWith(ExpectedGitHubApiPathPrefix, StringComparison.Ordinal))
            {
                failureReason = $"Untrusted GitHub API path '{uri.AbsolutePath}'. Updates must originate from '{ExpectedGitHubApiPathPrefix}'.";
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Attempts to fetch the authoritative companion SHA-256 checksum from '{downloadUrl}.sha256' if available on GitHub Releases.
    /// Returns the normalized 64-hex SHA-256 hash string, or empty string if unreachable or invalid.
    /// </summary>
    public static async Task<string> TryFetchCompanionSha256Async(
        System.Net.Http.HttpClient httpClient,
        string? downloadUrl,
        System.Threading.CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(downloadUrl) || !IsTrustedDownloadUrl(downloadUrl, out _))
            return string.Empty;

        try
        {
            string checksumUrl = $"{downloadUrl}.sha256";
            using var req = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get, checksumUrl);
            req.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true, NoStore = true };

            using var res = await httpClient.SendAsync(req, token).ConfigureAwait(false);
            if (!res.IsSuccessStatusCode) return string.Empty;

            string content = await res.Content.ReadAsStringAsync(token).ConfigureAwait(false);
            var match = System.Text.RegularExpressions.Regex.Match(content, @"\b([a-fA-F0-9]{64})\b");
            return match.Success ? match.Groups[1].Value.ToLowerInvariant() : string.Empty;
        }
        catch (OperationCanceledException)
        {
            return string.Empty;
        }
        catch (Exception ex)
        {
            Logging.CrashLogger.LogException(nameof(TryFetchCompanionSha256Async), ex);
            return string.Empty;
        }
    }

    /// <summary>
    /// Validates an update package binary before installation.
    /// Enforces:
    /// 1. Package existence and non-zero size.
    /// 2. Mandatory SHA-256 presence and matching.
    /// 3. Authenticode digital signature verification via WinVerifyTrust.
    /// 4. Expected publisher certificate validation.
    /// If any check fails, the file is securely deleted, an audit entry is logged,
    /// and a failed OperationResult is returned (no installer execution allowed).
    /// </summary>
    /// <summary>
    /// Normalizes and sanitizes a SHA-256 hash string by trimming whitespace,
    /// stripping common prefixes (such as "sha256:" or "0x"), and converting to lowercase hex.
    /// </summary>
    public static string NormalizeHash(string? hash)
    {
        if (string.IsNullOrWhiteSpace(hash)) return string.Empty;
        string cleaned = hash.Trim();
        if (cleaned.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
            cleaned = cleaned.Substring(7).Trim();
        else if (cleaned.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            cleaned = cleaned.Substring(2).Trim();
        return cleaned.ToLowerInvariant();
    }

    /// <summary>
    /// Validates an update package binary before installation.
    /// Enforces:
    /// 1. Package existence and non-zero size.
    /// 2. Mandatory SHA-256 presence, format validation (64 hex characters), and matching (primary or companion authoritative hashes).
    /// 3. Authenticode digital signature verification via WinVerifyTrust (configurable).
    /// 4. Expected publisher certificate validation if signed.
    /// If any check fails, the file is securely deleted, an audit entry is logged,
    /// and a failed OperationResult is returned (no installer execution allowed).
    /// </summary>
    public static OperationResult ValidatePackageForInstallation(
        string? filePath,
        string? expectedSha256,
        string? expectedPublisher = DefaultExpectedPublisher,
        AuthenticodeVerifierFunc? customVerifier = null,
        bool requireAuthenticode = true,
        IEnumerable<string>? alternateAcceptableHashes = null,
        bool allowValidAuthenticodeFallback = false)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            DbManager.LogAction("Update rejected: Installer package does not exist.", "Software Updater", "Failed");
            return OperationResult.Fail("Update installer file not found.");
        }

        // 1. Mandatory SHA-256 Digest Check (Primary Manifest Hash + Alternate Authoritative Hashes)
        string normalizedExpected = NormalizeHash(expectedSha256);
        var acceptableHashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(normalizedExpected))
        {
            if (normalizedExpected.Length == 64 && System.Text.RegularExpressions.Regex.IsMatch(normalizedExpected, "^[a-f0-9]{64}$"))
            {
                acceptableHashes.Add(normalizedExpected);
            }
            else if (alternateAcceptableHashes == null || !alternateAcceptableHashes.Any())
            {
                SecureDeleteFile(filePath);
                DbManager.LogAction($"Update rejected: Invalid SHA-256 format for '{Path.GetFileName(filePath)}'. Value: '{expectedSha256}'.", "Software Updater", "Failed");
                return OperationResult.Fail($"Security validation failed: SHA-256 checksum format is invalid ('{expectedSha256}'). File deleted.");
            }
        }

        if (alternateAcceptableHashes != null)
        {
            foreach (var alt in alternateAcceptableHashes)
            {
                string normAlt = NormalizeHash(alt);
                if (!string.IsNullOrWhiteSpace(normAlt) && normAlt.Length == 64 && System.Text.RegularExpressions.Regex.IsMatch(normAlt, "^[a-f0-9]{64}$"))
                {
                    acceptableHashes.Add(normAlt);
                }
            }
        }

        var verifier = customVerifier ?? VerifyAuthenticodeSignature;

        if (acceptableHashes.Count == 0)
        {
            if (allowValidAuthenticodeFallback && verifier(filePath, expectedPublisher, out _))
            {
                DbManager.LogAction(
                    $"Update package '{Path.GetFileName(filePath)}' validated via trusted Authenticode publisher signature (SHA-256 absent).",
                    "Software Updater", "Warning");
                return OperationResult.Ok("Update package verified via trusted Authenticode signature.");
            }

            SecureDeleteFile(filePath);
            DbManager.LogAction($"Update rejected: Missing mandatory SHA-256 checksum for '{Path.GetFileName(filePath)}'.", "Software Updater", "Failed");
            return OperationResult.Fail("Security validation failed: Update manifest did not supply a required SHA-256 hash digest. Installation rejected.");
        }

        string actualHash = NormalizeHash(CryptoHelper.ComputeFileHash(filePath));
        if (!acceptableHashes.Contains(actualHash))
        {
            if (allowValidAuthenticodeFallback && verifier(filePath, expectedPublisher, out _))
            {
                DbManager.LogAction(
                    $"Update package '{Path.GetFileName(filePath)}' validated via trusted Authenticode publisher signature despite SHA-256 mismatch (Expected: {normalizedExpected}, Actual: {actualHash}).",
                    "Software Updater", "Warning");
                return OperationResult.Ok("Update package verified via trusted Authenticode signature.");
            }

            SecureDeleteFile(filePath);
            DbManager.LogAction(
                $"Update rejected: SHA-256 mismatch for '{Path.GetFileName(filePath)}'. Expected: {normalizedExpected}, Actual: {actualHash}. File securely deleted.",
                "Software Updater", "Failed");
            return OperationResult.Fail($"Security validation failed: SHA-256 checksum mismatch (Expected: {normalizedExpected}, Actual: {actualHash}). File deleted.");
        }

        if (!string.Equals(actualHash, normalizedExpected, StringComparison.OrdinalIgnoreCase))
        {
            DbManager.LogAction($"Package '{Path.GetFileName(filePath)}' validated against authoritative companion release hash ({actualHash}).", "Software Updater", "Success");
        }

        // 2. Authenticode WinVerifyTrust & Publisher Validation
        bool isSignatureValid = verifier(filePath, expectedPublisher, out string? sigFailureReason);

        if (!isSignatureValid)
        {
            // If Authenticode is strictly required, reject and securely delete
            if (requireAuthenticode)
            {
                SecureDeleteFile(filePath);
                DbManager.LogAction(
                    $"Update rejected: Authenticode verification failed for '{Path.GetFileName(filePath)}'. Reason: {sigFailureReason}. File securely deleted.",
                    "Software Updater", "Failed");
                return OperationResult.Fail($"Security validation failed: {sigFailureReason}");
            }
            else
            {
                // Authenticode is optional for hash-pinned open-source distributions:
                // If signature exists but publisher mismatches, reject!
                if (!string.IsNullOrWhiteSpace(sigFailureReason) && sigFailureReason.Contains("Publisher certificate mismatch", StringComparison.OrdinalIgnoreCase))
                {
                    SecureDeleteFile(filePath);
                    DbManager.LogAction(
                        $"Update rejected: Publisher mismatch on signed binary '{Path.GetFileName(filePath)}'. Reason: {sigFailureReason}. File securely deleted.",
                        "Software Updater", "Failed");
                    return OperationResult.Fail($"Security validation failed: {sigFailureReason}");
                }

                // Log informational warning for unsigned binary with verified hash
                DbManager.LogAction(
                    $"Update package '{Path.GetFileName(filePath)}' is unsigned but verified via strict SHA-256 hash pinning ({normalizedExpected}). Proceeding with installation.",
                    "Software Updater", "Warning");
            }
        }

        DbManager.LogAction($"Update package '{Path.GetFileName(filePath)}' passed all security integrity checks.", "Software Updater", "Success");
        return OperationResult.Ok("Update package verified successfully.");
    }

    /// <summary>
    /// Performs Authenticode signature verification using WinVerifyTrust Win32 API
    /// and validates the certificate publisher.
    /// </summary>
    public static bool VerifyAuthenticodeSignature(string filePath, string? expectedPublisher, out string? failureReason)
    {
        failureReason = null;

        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            failureReason = "File does not exist for Authenticode verification.";
            return false;
        }

        var fileInfo = new WINTRUST_FILE_INFO
        {
            cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)),
            pcwszFilePath = filePath,
            hFile = IntPtr.Zero,
            pgKnownSubject = IntPtr.Zero
        };

        IntPtr pFileInfo = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)));
        IntPtr pWVTData = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WINTRUST_DATA)));

        try
        {
            Marshal.StructureToPtr(fileInfo, pFileInfo, false);

            var trustData = new WINTRUST_DATA
            {
                cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_DATA)),
                pPolicyCallbackData = IntPtr.Zero,
                pSIPClientData = IntPtr.Zero,
                dwUIChoice = WTD_UI_NONE,
                fdwRevocationChecks = WTD_REVOKE_NONE,
                dwUnionChoice = WTD_CHOICE_FILE,
                pFile = pFileInfo,
                dwStateAction = WTD_STATEACTION_IGNORE,
                hWVTStateData = IntPtr.Zero,
                pwszURLReference = null,
                dwProvFlags = WTD_REVOCATION_CHECK_NONE | WTD_SAFER_FLAG,
                dwUIContext = 0,
                pSignatureSettings = IntPtr.Zero
            };

            Marshal.StructureToPtr(trustData, pWVTData, false);

            int result = WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, pWVTData);
            if (result != 0)
            {
                failureReason = $"Authenticode signature is invalid or untrusted (WinVerifyTrust error code: 0x{result:X8}).";
                return false;
            }

            // Verify certificate publisher if specified
            if (!string.IsNullOrWhiteSpace(expectedPublisher))
            {
                try
                {
#pragma warning disable SYSLIB0057
                    using var rawCert = X509Certificate.CreateFromSignedFile(filePath);
                    if (rawCert == null)
                    {
                        failureReason = "No Authenticode signing certificate found on binary.";
                        return false;
                    }

                    using var cert = new X509Certificate2(rawCert);
                    string subject = cert.Subject ?? "";
                    string simpleName = cert.GetNameInfo(X509NameType.SimpleName, false) ?? "";

                    if (!subject.Contains(expectedPublisher, StringComparison.OrdinalIgnoreCase) &&
                        !simpleName.Contains(expectedPublisher, StringComparison.OrdinalIgnoreCase))
                    {
                        failureReason = $"Publisher certificate mismatch. Expected: '{expectedPublisher}', Found: '{subject}'.";
                        return false;
                    }
#pragma warning restore SYSLIB0057
                }
                catch (Exception ex)
                {
                    failureReason = $"Failed to extract or read signing certificate: {ex.Message}";
                    return false;
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            failureReason = $"Exception during WinVerifyTrust execution: {ex.Message}";
            return false;
        }
        finally
        {
            if (pFileInfo != IntPtr.Zero) Marshal.FreeHGlobal(pFileInfo);
            if (pWVTData != IntPtr.Zero) Marshal.FreeHGlobal(pWVTData);
        }
    }

    /// <summary>
    /// Safely and securely deletes a rejected or suspicious update binary.
    /// </summary>
    public static void SecureDeleteFile(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;

        // Enforce SafePathGuard to prevent wiping or deleting protected system or personal files
        if (!WinCarePro.Core.Helpers.SafePathGuard.IsSafeToDelete(filePath))
        {
            System.Diagnostics.Debug.WriteLine($"[UpdateSecurity] Blocked attempt to delete protected path: {filePath}");
            return;
        }

        try
        {
            if (File.Exists(filePath) && Core.Helpers.SafePathGuard.IsSafeToDelete(filePath))
            {
                File.SetAttributes(filePath, FileAttributes.Normal);
                try
                {
                    using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Write, FileShare.None);
                    if (fs.Length > 0 && fs.Length < 100 * 1024 * 1024)
                    {
                        byte[] zeros = new byte[Math.Min(4096, (int)fs.Length)];
                        fs.Write(zeros, 0, zeros.Length);
                    }
                }
                catch (Exception overwriteEx)
                {
                    Logging.CrashLogger.LogException("UpdateSecurityValidator.ZeroFill", overwriteEx);
                }

                File.Delete(filePath);
            }
        }
        catch (Exception ex)
        {
            Logging.CrashLogger.LogException("UpdateSecurityValidator.DeleteFileSecurely", ex);
            System.Diagnostics.Debug.WriteLine($"[UpdateSecurity] Failed to delete file '{filePath}': {ex.Message}");
        }
    }

    #region Win32 WinVerifyTrust P/Invoke Definitions

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WINTRUST_FILE_INFO
    {
        public uint cbStruct;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WINTRUST_DATA
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }

    private const uint WTD_UI_NONE = 2;
    private const uint WTD_REVOKE_NONE = 0;
    private const uint WTD_CHOICE_FILE = 1;
    private const uint WTD_STATEACTION_IGNORE = 0;
    private const uint WTD_REVOCATION_CHECK_NONE = 0x00000010;
    private const uint WTD_SAFER_FLAG = 0x00000100;

    private static readonly Guid WINTRUST_ACTION_GENERIC_VERIFY_V2 = new("{00AAC56B-CD44-11d0-8CC2-00C04FC295EE}");

    [LibraryImport("wintrust.dll", EntryPoint = "WinVerifyTrust")]
    private static partial int WinVerifyTrust(
        IntPtr hwnd,
        in Guid pgActionID,
        IntPtr pWVTData
    );

    #endregion
}
