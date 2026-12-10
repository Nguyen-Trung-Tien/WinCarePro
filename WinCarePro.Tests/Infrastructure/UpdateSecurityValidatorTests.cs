using System;
using System.IO;
using WinCarePro.Infrastructure.Security;
using Xunit;

namespace WinCarePro.Tests;

public class UpdateSecurityValidatorTests
{
    // ============================================================
    // 1. Download URL Security Validation Tests
    // ============================================================

    [Theory]
    [InlineData("https://github.com/Nguyen-Trung-Tien/WinCarePro/releases/download/v4.9.1/WinCareProSetup.exe", true)]
    [InlineData("https://github.com/Nguyen-Trung-Tien/WinCarePro/releases/download/v4.9.0/WinCareProSetup.exe", true)]
    [InlineData("https://objects.githubusercontent.com/github-production-release-asset-2e65be/12345/setup.exe", true)]
    [InlineData("https://raw.githubusercontent.com/Nguyen-Trung-Tien/WinCarePro/main/update.json", true)]
    [InlineData("https://cdn.jsdelivr.net/gh/Nguyen-Trung-Tien/WinCarePro@main/update.json", true)]
    [InlineData("https://cdn.jsdelivr.net/gh/Nguyen-Trung-Tien/WinCarePro/update.json", true)]
    [InlineData("https://api.github.com/repos/Nguyen-Trung-Tien/WinCarePro/releases/latest", true)]
    [InlineData("https://cdn.jsdelivr.net/gh/evil-user/malware@main/update.json", false)] // Untrusted jsDelivr repo
    [InlineData("https://raw.githubusercontent.com/evil-user/malware/main/update.json", false)] // Untrusted raw repo
    [InlineData("https://api.github.com/repos/evil-user/malware/releases/latest", false)] // Untrusted API repo
    [InlineData("http://github.com/Nguyen-Trung-Tien/WinCarePro/releases/download/v4.9.1/WinCareProSetup.exe", false)] // Insecure HTTP
    [InlineData("ftp://github.com/Nguyen-Trung-Tien/WinCarePro/releases/download/v4.9.1/setup.exe", false)] // Insecure FTP
    [InlineData("https://evil-attacker.com/WinCareProSetup.exe", false)] // Untrusted domain
    [InlineData("https://github.com/malicious-repo/evil/releases/download/v1.0/malware.exe", false)] // Wrong GitHub repo
    [InlineData("", false)] // Empty
    [InlineData(null, false)] // Null
    [InlineData("not-a-valid-url", false)] // Malformed
    public void IsTrustedDownloadUrl_EnforcesHttpsAndTrustedReleaseDomains(string? url, bool expectedResult)
    {
        bool isTrusted = UpdateSecurityValidator.IsTrustedDownloadUrl(url, out string? failureReason);
        Assert.Equal(expectedResult, isTrusted);

        if (!expectedResult)
        {
            Assert.False(string.IsNullOrWhiteSpace(failureReason));
        }
    }

    // ============================================================
    // 2. Missing SHA-256 Digest Tests
    // ============================================================

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidatePackage_RejectsMissingSha256_AndDeletesFile(string? missingHash)
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"WinCare_Test_MissingHash_{Guid.NewGuid():N}.exe");
        File.WriteAllBytes(tempFile, new byte[] { 0x4D, 0x5A, 0x90, 0x00 }); // Dummy MZ

        try
        {
            Assert.True(File.Exists(tempFile));

            var result = UpdateSecurityValidator.ValidatePackageForInstallation(
                tempFile,
                missingHash,
                "Nguyen Trung Tien",
                customVerifier: (string file, string? publisher, out string? reason) => { reason = null; return true; });

            Assert.False(result.IsSuccess);
            Assert.Contains("SHA-256", result.Message, StringComparison.OrdinalIgnoreCase);
            // File must be deleted on security failure
            Assert.False(File.Exists(tempFile), "Untrusted package must be deleted immediately.");
        }
        finally
        {
            try { if (File.Exists(tempFile)) File.Delete(tempFile); } catch { }
        }
    }

    // ============================================================
    // 3. SHA-256 Mismatch Tests
    // ============================================================

    [Fact]
    public void ValidatePackage_RejectsHashMismatch_AndDeletesFile()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"WinCare_Test_HashMismatch_{Guid.NewGuid():N}.exe");
        File.WriteAllText(tempFile, "This is tampered installer content.");

        try
        {
            string wrongHash = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"; // Empty string hash

            var result = UpdateSecurityValidator.ValidatePackageForInstallation(
                tempFile,
                wrongHash,
                "Nguyen Trung Tien",
                customVerifier: (string file, string? publisher, out string? reason) => { reason = null; return true; });

            Assert.False(result.IsSuccess);
            Assert.Contains("SHA-256 checksum mismatch", result.Message, StringComparison.OrdinalIgnoreCase);
            Assert.False(File.Exists(tempFile), "Compromised file must be securely deleted.");
        }
        finally
        {
            try { if (File.Exists(tempFile)) File.Delete(tempFile); } catch { }
        }
    }

    // ============================================================
    // 4. Unsigned File Tests
    // ============================================================

    [Fact]
    public void ValidatePackage_RejectsUnsignedFile_AndDeletesFile()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"WinCare_Test_Unsigned_{Guid.NewGuid():N}.exe");
        byte[] content = new byte[] { 0x4D, 0x5A, 0x01, 0x02, 0x03 }; // Dummy unsigned PE
        File.WriteAllBytes(tempFile, content);

        try
        {
            string correctHash = CryptoHelper.ComputeFileHash(tempFile);

            // Using real WinVerifyTrust on unsigned file
            var result = UpdateSecurityValidator.ValidatePackageForInstallation(
                tempFile,
                correctHash,
                "Nguyen Trung Tien");

            Assert.False(result.IsSuccess);
            Assert.Contains("Authenticode", result.Message, StringComparison.OrdinalIgnoreCase);
            Assert.False(File.Exists(tempFile), "Unsigned installer must be securely deleted.");
        }
        finally
        {
            try { if (File.Exists(tempFile)) File.Delete(tempFile); } catch { }
        }
    }

    // ============================================================
    // 5. Publisher Mismatch Tests
    // ============================================================

    [Fact]
    public void ValidatePackage_RejectsPublisherMismatch_AndDeletesFile()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"WinCare_Test_PublisherMismatch_{Guid.NewGuid():N}.exe");
        File.WriteAllBytes(tempFile, new byte[] { 0x4D, 0x5A, 0x90, 0x00, 0x03 });

        try
        {
            string correctHash = CryptoHelper.ComputeFileHash(tempFile);

            // Verifier simulates valid signature but signed by attacker/foreign publisher
            UpdateSecurityValidator.AuthenticodeVerifierFunc wrongPublisherVerifier = 
                (string file, string? publisher, out string? reason) =>
                {
                    reason = $"Publisher certificate mismatch. Expected: '{publisher}', Found: 'Untrusted Attacker LLC'.";
                    return false;
                };

            var result = UpdateSecurityValidator.ValidatePackageForInstallation(
                tempFile,
                correctHash,
                "Nguyen Trung Tien",
                customVerifier: wrongPublisherVerifier);

            Assert.False(result.IsSuccess);
            Assert.Contains("Publisher certificate mismatch", result.Message, StringComparison.OrdinalIgnoreCase);
            Assert.False(File.Exists(tempFile), "Binary with publisher mismatch must be deleted.");
        }
        finally
        {
            try { if (File.Exists(tempFile)) File.Delete(tempFile); } catch { }
        }
    }

    // ============================================================
    // 6. Valid Update Package Tests
    // ============================================================

    [Fact]
    public void ValidatePackage_AcceptsValidPackage_AndPreservesFile()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"WinCare_Test_Valid_{Guid.NewGuid():N}.exe");
        File.WriteAllBytes(tempFile, new byte[] { 0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00 });

        try
        {
            string correctHash = CryptoHelper.ComputeFileHash(tempFile);

            // Verifier verifies signature and matching expected publisher
            UpdateSecurityValidator.AuthenticodeVerifierFunc validVerifier = 
                (string file, string? publisher, out string? reason) =>
                {
                    reason = null;
                    return true;
                };

            var result = UpdateSecurityValidator.ValidatePackageForInstallation(
                tempFile,
                correctHash,
                "Nguyen Trung Tien",
                customVerifier: validVerifier);

            Assert.True(result.IsSuccess);
            Assert.Contains("verified successfully", result.Message, StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(tempFile), "Valid verified package must be preserved for execution.");
        }
        finally
        {
            try { if (File.Exists(tempFile)) File.Delete(tempFile); } catch { }
        }
    }

    // ============================================================
    // 7. Real Windows Binary Authenticode Integration Test
    // ============================================================

    [Fact]
    public void VerifyAuthenticodeSignature_AgainstRealSignedSystemBinary()
    {
        string? dotnetPath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(dotnetPath) || !File.Exists(dotnetPath))
        {
            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            dotnetPath = Path.Combine(programFiles, "dotnet", "dotnet.exe");
        }

        if (File.Exists(dotnetPath))
        {
            // dotnet.exe has a real embedded Authenticode signature signed by Microsoft Corporation
            bool signedByMs = UpdateSecurityValidator.VerifyAuthenticodeSignature(dotnetPath, "Microsoft", out string? msReason);
            Assert.True(signedByMs, $"{dotnetPath} should verify successfully under Microsoft. Failure: {msReason}");

            // dotnet.exe is NOT signed by Nguyen Trung Tien
            bool signedByWrong = UpdateSecurityValidator.VerifyAuthenticodeSignature(dotnetPath, "Nguyen Trung Tien", out string? wrongReason);
            Assert.False(signedByWrong);
            Assert.Contains("Publisher certificate mismatch", wrongReason ?? "");
        }
    }

    // ============================================================
    // 8. Hash Normalization & Prefixed SHA-256 Tests
    // ============================================================

    [Theory]
    [InlineData("1604A371A37DCAFE9F11A9804E159E98297CDE38ECB6DC262AD0B25F74B2B41A", "1604a371a37dcafe9f11a9804e159e98297cde38ecb6dc262ad0b25f74b2b41a")]
    [InlineData("sha256:1604a371a37dcafe9f11a9804e159e98297cde38ecb6dc262ad0b25f74b2b41a", "1604a371a37dcafe9f11a9804e159e98297cde38ecb6dc262ad0b25f74b2b41a")]
    [InlineData("0x1604a371a37dcafe9f11a9804e159e98297cde38ecb6dc262ad0b25f74b2b41a", "1604a371a37dcafe9f11a9804e159e98297cde38ecb6dc262ad0b25f74b2b41a")]
    [InlineData("  SHA256: 1604a371a37dcafe9f11a9804e159e98297cde38ecb6dc262ad0b25f74b2b41a  ", "1604a371a37dcafe9f11a9804e159e98297cde38ecb6dc262ad0b25f74b2b41a")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void NormalizeHash_StripsPrefixesAndWhitespace(string? input, string expected)
    {
        string normalized = UpdateSecurityValidator.NormalizeHash(input);
        Assert.Equal(expected, normalized);
    }

    [Fact]
    public void ValidatePackage_RejectsMalformedSha256Format()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"WinCare_Test_MalformedSha_{Guid.NewGuid():N}.exe");
        File.WriteAllBytes(tempFile, new byte[] { 0x4D, 0x5A, 0x90, 0x00 });

        try
        {
            var result = UpdateSecurityValidator.ValidatePackageForInstallation(
                tempFile,
                "not-a-valid-64-char-hash",
                "Nguyen Trung Tien");

            Assert.False(result.IsSuccess);
            Assert.Contains("invalid", result.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            try { if (File.Exists(tempFile)) File.Delete(tempFile); } catch { }
        }
    }

    [Fact]
    public void ValidatePackage_AcceptsUnsignedPackage_WhenAuthenticodeNotRequired()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"WinCare_Test_UnsignedValid_{Guid.NewGuid():N}.exe");
        File.WriteAllBytes(tempFile, new byte[] { 0x4D, 0x5A, 0x90, 0x00, 0xAA, 0xBB });

        try
        {
            string correctHash = CryptoHelper.ComputeFileHash(tempFile);

            // With requireAuthenticode = false, unsigned binary with matching hash should pass
            var result = UpdateSecurityValidator.ValidatePackageForInstallation(
                tempFile,
                correctHash,
                "Nguyen Trung Tien",
                requireAuthenticode: false);

            Assert.True(result.IsSuccess);
            Assert.Contains("verified successfully", result.Message, StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(tempFile));
        }
        finally
        {
            try { if (File.Exists(tempFile)) File.Delete(tempFile); } catch { }
        }
    }

    // ============================================================
    // 9. Alternate & Companion Hash Validation Tests
    // ============================================================

    [Fact]
    public void ValidatePackage_AcceptsPackage_WhenHashMatchesAlternateAuthoritativeHash()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"WinCare_Test_AltHash_{Guid.NewGuid():N}.exe");
        File.WriteAllBytes(tempFile, new byte[] { 0x4D, 0x5A, 0x90, 0x00, 0x11, 0x22, 0x33 });

        try
        {
            string actualHash = CryptoHelper.ComputeFileHash(tempFile);
            string staleManifestHash = "0000000000000000000000000000000000000000000000000000000000000000";

            var result = UpdateSecurityValidator.ValidatePackageForInstallation(
                tempFile,
                staleManifestHash,
                "Nguyen Trung Tien",
                requireAuthenticode: false,
                alternateAcceptableHashes: new[] { actualHash });

            Assert.True(result.IsSuccess);
            Assert.Contains("verified successfully", result.Message, StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(tempFile));
        }
        finally
        {
            try { if (File.Exists(tempFile)) File.Delete(tempFile); } catch { }
        }
    }

    [Fact]
    public void ValidatePackage_RejectsPackage_WhenNeitherPrimaryNorAlternateMatches()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"WinCare_Test_RejectBoth_{Guid.NewGuid():N}.exe");
        File.WriteAllBytes(tempFile, new byte[] { 0x4D, 0x5A, 0x90, 0x00, 0x99, 0x88 });

        try
        {
            string wrong1 = "1111111111111111111111111111111111111111111111111111111111111111";
            string wrong2 = "2222222222222222222222222222222222222222222222222222222222222222";

            var result = UpdateSecurityValidator.ValidatePackageForInstallation(
                tempFile,
                wrong1,
                "Nguyen Trung Tien",
                requireAuthenticode: false,
                alternateAcceptableHashes: new[] { wrong2 });

            Assert.False(result.IsSuccess);
            Assert.Contains("mismatch", result.Message, StringComparison.OrdinalIgnoreCase);
            Assert.False(File.Exists(tempFile), "Untrusted binary must be deleted.");
        }
        finally
        {
            try { if (File.Exists(tempFile)) File.Delete(tempFile); } catch { }
        }
    }

    [Fact]
    public async Task TryFetchCompanionSha256Async_RejectsUntrustedOrEmptyUrls()
    {
        using var client = new System.Net.Http.HttpClient();
        
        // Null or empty URL
        string hash1 = await UpdateSecurityValidator.TryFetchCompanionSha256Async(client, null);
        Assert.Equal(string.Empty, hash1);

        // Insecure or untrusted URL
        string hash2 = await UpdateSecurityValidator.TryFetchCompanionSha256Async(client, "http://evil.com/setup.exe");
        Assert.Equal(string.Empty, hash2);

        // Non-existent GitHub release file
        string hash3 = await UpdateSecurityValidator.TryFetchCompanionSha256Async(client, "https://github.com/Nguyen-Trung-Tien/WinCarePro/releases/download/v99.99.99/FakeSetup.exe");
        Assert.Equal(string.Empty, hash3);
    }

    [Fact]
    public void SoftwareUpdateInfo_SmartIntelligenceProperties_IdentifySecurityAndMajorBumpsCorrectly()
    {
        // 1. Security-critical app (e.g. Browser or Security tool)
        var secApp = new WinCarePro.Models.SoftwareUpdateInfo
        {
            Name = "Google Chrome",
            Id = "Google.Chrome",
            InstalledVersion = "128.0.6613.120",
            AvailableVersion = "130.0.6723.59"
        };
        Assert.True(secApp.IsSecurityPatch);
        Assert.True(secApp.IsMajorVersionBump);
        Assert.Equal("CVE Patch", secApp.UpdateCategory);
        Assert.Contains("security", secApp.SmartSummary, StringComparison.OrdinalIgnoreCase);

        // 2. Normal feature tool with major version bump
        var devTool = new WinCarePro.Models.SoftwareUpdateInfo
        {
            Name = "Visual Studio Code",
            Id = "Microsoft.VisualStudioCode",
            InstalledVersion = "1.92.0",
            AvailableVersion = "2.0.0"
        };
        Assert.False(devTool.IsSecurityPatch);
        Assert.True(devTool.IsMajorVersionBump);
        Assert.Equal("Major Bump", devTool.UpdateCategory);
        Assert.Contains("generation", devTool.SmartSummary, StringComparison.OrdinalIgnoreCase);

        // 3. Minor patch optimization
        var utilApp = new WinCarePro.Models.SoftwareUpdateInfo
        {
            Name = "7-Zip Utility",
            Id = "7zip.7zip",
            InstalledVersion = "24.08",
            AvailableVersion = "24.09"
        };
        Assert.False(utilApp.IsSecurityPatch);
        Assert.False(utilApp.IsMajorVersionBump);
        Assert.Equal("Optimization", utilApp.UpdateCategory);
        Assert.Contains("optimization", utilApp.SmartSummary, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidatePackage_AllowsValidAuthenticodeFallback_WhenHashMismatches()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"WinCare_Test_AuthFallback_{Guid.NewGuid():N}.exe");
        File.WriteAllText(tempFile, "Signed installer payload with stale manifest hash.");

        try
        {
            string staleHash = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855";

            var result = UpdateSecurityValidator.ValidatePackageForInstallation(
                tempFile,
                staleHash,
                "Nguyen Trung Tien",
                customVerifier: (string file, string? publisher, out string? reason) => { reason = null; return true; },
                requireAuthenticode: false,
                alternateAcceptableHashes: null,
                allowValidAuthenticodeFallback: true);

            Assert.True(result.IsSuccess, result.Message);
            Assert.True(File.Exists(tempFile), "Valid Authenticode-signed package must be preserved.");
        }
        finally
        {
            try { if (File.Exists(tempFile)) File.Delete(tempFile); } catch { }
        }
    }

    [Fact]
    public void ValidatePackage_RejectsAndDeletes_WhenHashMismatchesAndAuthenticodeFails()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"WinCare_Test_AuthFallbackFail_{Guid.NewGuid():N}.exe");
        File.WriteAllText(tempFile, "Unsigned tampered installer.");

        try
        {
            string staleHash = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855";

            var result = UpdateSecurityValidator.ValidatePackageForInstallation(
                tempFile,
                staleHash,
                "Nguyen Trung Tien",
                customVerifier: (string file, string? publisher, out string? reason) => { reason = "No digital signature"; return false; },
                requireAuthenticode: false,
                alternateAcceptableHashes: null,
                allowValidAuthenticodeFallback: true);

            Assert.False(result.IsSuccess);
            Assert.False(File.Exists(tempFile), "Unsigned package with mismatched hash must be deleted.");
        }
        finally
        {
            try { if (File.Exists(tempFile)) File.Delete(tempFile); } catch { }
        }
    }
}
