using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using WinCarePro.Infrastructure.Services;
using Xunit;

namespace WinCarePro.Tests;

public class AppUpdateServiceTests
{
    private sealed class MockHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, int, HttpResponseMessage> _handler;
        public int CallCount { get; private set; }
        public List<string> RequestedUrls { get; } = new();

        public MockHttpMessageHandler(Func<HttpRequestMessage, int, HttpResponseMessage> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            if (request.RequestUri != null)
            {
                RequestedUrls.Add(request.RequestUri.ToString());
            }
            return Task.FromResult(_handler(request, CallCount));
        }
    }

    [Fact]
    public async Task CheckForUpdatesAsync_FallsBackToJsDelivr_WhenGitHubRawFails()
    {
        string manifestJson = """
        {
          "version": "9.9.0",
          "downloadUrl": "https://github.com/Nguyen-Trung-Tien/WinCarePro/releases/download/v9.9.0/WinCareProSetup.exe",
          "sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
          "changelog": "CDN fallback test"
        }
        """;

        var handler = new MockHttpMessageHandler((req, _) =>
        {
            string host = req.RequestUri!.Host;
            if (host == "raw.githubusercontent.com")
            {
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            }
            if (host == "cdn.jsdelivr.net")
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(manifestJson, Encoding.UTF8, "application/json")
                };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var httpClient = new HttpClient(handler);
        var service = new AppUpdateService(httpClient);

        var result = await service.CheckForUpdatesAsync(false, new Version(7, 0, 0));

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Data);
        Assert.True(result.Data!.HasUpdate);
        Assert.Equal("9.9.0", result.Data.VersionString);
        Assert.Equal("jsDelivr CDN", result.Data.SourceEndpoint);
        Assert.Contains(handler.RequestedUrls, u => u.Contains("raw.githubusercontent.com"));
        Assert.Contains(handler.RequestedUrls, u => u.Contains("cdn.jsdelivr.net"));
    }

    [Fact]
    public async Task CheckForUpdatesAsync_FallsBackToGitHubReleasesApi_WhenRawAndJsDelivrFail()
    {
        string releaseApiJson = """
        {
          "tag_name": "v8.1.2",
          "body": "Release notes from GitHub API",
          "html_url": "https://github.com/Nguyen-Trung-Tien/WinCarePro/releases/tag/v8.1.2",
          "assets": [
            {
              "name": "WinCareProSetup.exe",
              "browser_download_url": "https://github.com/Nguyen-Trung-Tien/WinCarePro/releases/download/v8.1.2/WinCareProSetup.exe"
            }
          ]
        }
        """;

        var handler = new MockHttpMessageHandler((req, _) =>
        {
            string host = req.RequestUri!.Host;
            if (host is "raw.githubusercontent.com" or "cdn.jsdelivr.net")
            {
                return new HttpResponseMessage(HttpStatusCode.BadGateway);
            }
            if (host == "api.github.com")
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(releaseApiJson, Encoding.UTF8, "application/json")
                };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var httpClient = new HttpClient(handler);
        var service = new AppUpdateService(httpClient);

        var result = await service.CheckForUpdatesAsync(false, new Version(7, 0, 0));

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Data);
        Assert.True(result.Data!.HasUpdate);
        Assert.Equal("8.1.2", result.Data.VersionString);
        Assert.Equal("GitHub Releases API", result.Data.SourceEndpoint);
        Assert.Contains("WinCareProSetup.exe", result.Data.DownloadUrl);
    }

    [Fact]
    public async Task CheckForUpdatesAsync_ReturnsFailure_WhenAllEndpointsFail()
    {
        var handler = new MockHttpMessageHandler((_, _) =>
            new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        using var httpClient = new HttpClient(handler);
        var service = new AppUpdateService(httpClient);

        var result = await service.CheckForUpdatesAsync(false, new Version(7, 0, 0));

        Assert.False(result.IsSuccess);
        Assert.Contains("Unable to reach any CDN update endpoint", result.Message);
    }

    [Theory]
    [InlineData("7.0.1", "7.0.0", true)]
    [InlineData("7.0.0", "7.0.0", false)]
    [InlineData("7.0.0-beta.1", "7.0.0", false)]
    [InlineData("7.0.1-beta.1", "7.0.0", true)]
    [InlineData("v7.1.0", "7.0.0", true)]
    public void IsNewerVersion_HandlesSemVerAndPrereleasesCorrectly(string remote, string current, bool expected)
    {
        bool actual = AppUpdateService.IsNewerVersion(remote, Version.Parse(current));
        Assert.Equal(expected, actual);
    }

    [Fact]
    public async Task DownloadAndVerifyPackageAsync_ResumesPartialDownload_AndVerifiesSha256()
    {
        byte[] payload = Encoding.UTF8.GetBytes("MZ-WINCARE-UPDATE-PAYLOAD-0123456789ABCDEF");
        string expectedSha256 = Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();

        string tempDir = Path.Combine(Path.GetTempPath(), $"WinCareUpdateTest_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            string partPath = Path.Combine(tempDir, "WinCarePro_Setup_v7.1.0.exe.part");
            int splitOffset = 12;
            await File.WriteAllBytesAsync(partPath, payload[..splitOffset]);

            var handler = new MockHttpMessageHandler((req, _) =>
            {
                if (req.RequestUri!.AbsolutePath.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase))
                {
                    return new HttpResponseMessage(HttpStatusCode.NotFound);
                }

                if (req.Headers.Range != null)
                {
                    var range = new RangeItemHeaderValue(splitOffset, payload.Length - 1);
                    var content = new ByteArrayContent(payload[splitOffset..]);
                    content.Headers.ContentLength = payload.Length - splitOffset;
                    content.Headers.ContentRange = new ContentRangeHeaderValue(splitOffset, payload.Length - 1, payload.Length);
                    return new HttpResponseMessage(HttpStatusCode.PartialContent)
                    {
                        Content = content
                    };
                }

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(payload)
                };
            });

            using var httpClient = new HttpClient(handler);
            var service = new AppUpdateService(httpClient);
            var manifest = new AppUpdateManifest(
                "7.1.0",
                "https://github.com/Nguyen-Trung-Tien/WinCarePro/releases/download/v7.1.0/WinCareProSetup.exe",
                expectedSha256,
                "Test",
                "",
                true);

            var result = await service.DownloadAndVerifyPackageAsync(manifest, tempDir);

            Assert.True(result.IsSuccess, result.Message);
            Assert.NotNull(result.Data);
            Assert.True(File.Exists(result.Data));
            Assert.False(File.Exists(partPath));
            Assert.Equal(payload, await File.ReadAllBytesAsync(result.Data!));
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public async Task DownloadAndVerifyPackageAsync_SkipsUntrustedMirror_AndUsesTrustedFallback()
    {
        byte[] payload = Encoding.UTF8.GetBytes("MZ-TRUSTED-FALLBACK-PAYLOAD");
        string expectedSha256 = Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();
        string tempDir = Path.Combine(Path.GetTempPath(), $"WinCareUpdateMirrorTest_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var handler = new MockHttpMessageHandler((req, _) =>
            {
                if (req.RequestUri!.AbsolutePath.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase))
                {
                    return new HttpResponseMessage(HttpStatusCode.NotFound);
                }
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(payload)
                };
            });

            using var httpClient = new HttpClient(handler);
            var service = new AppUpdateService(httpClient);
            var manifest = new AppUpdateManifest(
                "7.1.0",
                "https://evil-attacker.example.com/malware.exe",
                expectedSha256,
                "Test",
                "",
                true,
                new[] { "https://github.com/Nguyen-Trung-Tien/WinCarePro/releases/download/v7.1.0/WinCareProSetup.exe" });

            var result = await service.DownloadAndVerifyPackageAsync(manifest, tempDir);

            Assert.True(result.IsSuccess, result.Message);
            Assert.DoesNotContain(handler.RequestedUrls, u => u.Contains("evil-attacker.example.com"));
            Assert.Contains(handler.RequestedUrls, u => u.Contains("github.com/Nguyen-Trung-Tien/WinCarePro"));
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public async Task DownloadAndVerifyPackageAsync_ReconcilesMistypedManifestHash_ViaGitHubReleaseAssetDigest()
    {
        byte[] payload = Encoding.UTF8.GetBytes("MZ-RECONCILED-RELEASE-PAYLOAD");
        string realSha256 = Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();
        string wrongManifestHash = "0000000000000000000000000000000000000000000000000000000000000000";

        string releaseApiJson = $$"""
        {
          "tag_name": "v7.2.0",
          "assets": [
            {
              "name": "WinCareProSetup.exe",
              "digest": "sha256:{{realSha256}}",
              "browser_download_url": "https://github.com/Nguyen-Trung-Tien/WinCarePro/releases/download/v7.2.0/WinCareProSetup.exe"
            }
          ]
        }
        """;

        string tempDir = Path.Combine(Path.GetTempPath(), $"WinCareUpdateReconcile_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var handler = new MockHttpMessageHandler((req, _) =>
            {
                if (req.RequestUri!.Host == "api.github.com")
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(releaseApiJson, Encoding.UTF8, "application/json")
                    };
                }
                if (req.RequestUri.AbsolutePath.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase))
                {
                    return new HttpResponseMessage(HttpStatusCode.NotFound);
                }
                if (req.RequestUri.Host == "cdn.jsdelivr.net")
                {
                    return new HttpResponseMessage(HttpStatusCode.NotFound);
                }
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(payload)
                };
            });

            using var httpClient = new HttpClient(handler);
            var service = new AppUpdateService(httpClient);
            var manifest = new AppUpdateManifest(
                "7.2.0",
                "https://github.com/Nguyen-Trung-Tien/WinCarePro/releases/download/v7.2.0/WinCareProSetup.exe",
                wrongManifestHash,
                "Test",
                "",
                true,
                SourceEndpoint: "GitHub Raw");

            var result = await service.DownloadAndVerifyPackageAsync(manifest, tempDir);

            Assert.True(result.IsSuccess, result.Message);
            Assert.NotNull(result.Data);
            Assert.True(File.Exists(result.Data));
            Assert.Contains(handler.RequestedUrls, u => u.Contains("api.github.com/repos/Nguyen-Trung-Tien/WinCarePro/releases/tags/v7.2.0"));
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
        }
    }
}
