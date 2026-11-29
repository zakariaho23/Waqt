using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Waqt.Models;

namespace Waqt.Services;

public sealed class UpdateCheckResult
{
    public bool IsUpdateAvailable { get; init; }
    public string CurrentVersion { get; init; } = "1.0.0";
    public string LatestVersion { get; init; } = "1.0.0";
    public string ReleaseUrl { get; init; } = string.Empty;
    public string? DownloadUrl { get; init; }
    public string? AssetName { get; init; }
    public string? ErrorMessage { get; init; }
}

/// <summary>
/// Checks GitHub Releases for newer versions of Waqt and performs in-place self-updates.
/// </summary>
public sealed class UpdateService
{
    private const string LatestReleaseApiUrl = "https://api.github.com/repos/zakariaho23/Waqt/releases/latest";

    private static readonly HttpClient Http = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Waqt-Updater/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    public static string GetCurrentVersionString()
    {
        Version? v = Assembly.GetExecutingAssembly().GetName().Version;
        if (v == null) return "1.0.0";
        return $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}";
    }

    public static bool CanSelfUpdate()
    {
        string? exePath = Environment.ProcessPath;
        return !string.IsNullOrEmpty(exePath) &&
               Path.GetFileName(exePath).Equals("Waqt.exe", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<UpdateCheckResult> CheckForUpdatesAsync()
    {
        string currentStr = GetCurrentVersionString();
        Version currentVer = Version.TryParse(currentStr, out Version? parsedCurrent)
            ? parsedCurrent
            : new Version(1, 0, 0);

        try
        {
            using HttpResponseMessage response = await Http.GetAsync(LatestReleaseApiUrl);
            if (!response.IsSuccessStatusCode)
            {
                return new UpdateCheckResult
                {
                    IsUpdateAvailable = false,
                    CurrentVersion = currentStr,
                    LatestVersion = currentStr,
                    ErrorMessage = $"GitHub returned {(int)response.StatusCode}"
                };
            }

            string json = await response.Content.ReadAsStringAsync();
            GitHubRelease? release = JsonSerializer.Deserialize<GitHubRelease>(json);
            if (release == null || string.IsNullOrWhiteSpace(release.TagName))
            {
                return new UpdateCheckResult
                {
                    IsUpdateAvailable = false,
                    CurrentVersion = currentStr,
                    LatestVersion = currentStr,
                    ErrorMessage = "Invalid release metadata"
                };
            }

            string latestStr = release.TagName.Trim().TrimStart('v', 'V');
            if (!Version.TryParse(latestStr, out Version? latestVer))
            {
                return new UpdateCheckResult
                {
                    IsUpdateAvailable = false,
                    CurrentVersion = currentStr,
                    LatestVersion = latestStr,
                    ReleaseUrl = release.HtmlUrl ?? string.Empty
                };
            }

            // Normalize 3-part comparison (Major.Minor.Build)
            var normCurrent = new Version(currentVer.Major, currentVer.Minor, Math.Max(0, currentVer.Build));
            var normLatest = new Version(latestVer.Major, latestVer.Minor, Math.Max(0, latestVer.Build));

            bool isNewer = normLatest > normCurrent;
            GitHubAsset? asset = SelectMatchingAsset(release.Assets);

            return new UpdateCheckResult
            {
                IsUpdateAvailable = isNewer,
                CurrentVersion = currentStr,
                LatestVersion = latestStr,
                ReleaseUrl = release.HtmlUrl ?? "https://github.com/zakariaho23/Waqt/releases",
                DownloadUrl = asset?.BrowserDownloadUrl,
                AssetName = asset?.Name
            };
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[UpdateService] Check failed: {ex.Message}");
            return new UpdateCheckResult
            {
                IsUpdateAvailable = false,
                CurrentVersion = currentStr,
                LatestVersion = currentStr,
                ErrorMessage = "Could not reach GitHub"
            };
        }
    }

    public async Task<bool> DownloadAndApplyUpdateAsync(UpdateCheckResult update, IProgress<double>? progress = null)
    {
        if (string.IsNullOrWhiteSpace(update.DownloadUrl) || !CanSelfUpdate())
        {
            return false;
        }

        string? currentExePath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(currentExePath))
        {
            return false;
        }

        string updatesDir = Path.Combine(AppSettings.GetAppDataPath(), "updates");
        string extractDir = Path.Combine(updatesDir, "extracted");
        string zipPath = Path.Combine(updatesDir, "update.zip");

        if (Directory.Exists(updatesDir))
        {
            Directory.Delete(updatesDir, true);
        }
        Directory.CreateDirectory(extractDir);

        // Download zip with progress reporting
        using (HttpResponseMessage response = await Http.GetAsync(update.DownloadUrl, HttpCompletionOption.ResponseHeadersRead))
        {
            response.EnsureSuccessStatusCode();
            long? totalBytes = response.Content.Headers.ContentLength;

            await using Stream contentStream = await response.Content.ReadAsStreamAsync();
            await using var fileStream = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);

            byte[] buffer = new byte[81920];
            long totalRead = 0;
            int read;
            while ((read = await contentStream.ReadAsync(buffer)) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, read));
                totalRead += read;
                if (totalBytes is > 0)
                {
                    progress?.Report(Math.Clamp((double)totalRead / totalBytes.Value * 100.0, 0.0, 100.0));
                }
            }
        }

        progress?.Report(100.0);

        ZipFile.ExtractToDirectory(zipPath, extractDir, overwriteFiles: true);
        string? newExePath = Directory.GetFiles(extractDir, "Waqt.exe", SearchOption.AllDirectories).FirstOrDefault();
        if (string.IsNullOrEmpty(newExePath) || !File.Exists(newExePath))
        {
            return false;
        }

        // Write a small Windows batch script to wait for exit, swap Waqt.exe, and relaunch
        string scriptPath = Path.Combine(updatesDir, "apply_update.cmd");
        int pid = Environment.ProcessId;
        string script = $"""
            @echo off
            setlocal
            :waitloop
            tasklist /FI "PID eq {pid}" 2>NUL | find /I "{pid}" >NUL
            if "%ERRORLEVEL%"=="0" (
                timeout /t 1 /nobreak >NUL
                goto waitloop
            )
            set /a tries=0
            :copyloop
            copy /Y "{newExePath}" "{currentExePath}" >NUL 2>&1
            if errorlevel 1 (
                set /a tries+=1
                if %tries% LSS 10 (
                    timeout /t 1 /nobreak >NUL
                    goto copyloop
                )
                exit /b 1
            )
            start "" "{currentExePath}"
            exit /b 0
            """;

        await File.WriteAllTextAsync(scriptPath, script);

        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/c \"{scriptPath}\"",
            CreateNoWindow = true,
            UseShellExecute = false,
            WindowStyle = ProcessWindowStyle.Hidden
        });

        return true;
    }

    private static GitHubAsset? SelectMatchingAsset(List<GitHubAsset>? assets)
    {
        if (assets == null || assets.Count == 0) return null;

        bool isStandalone = false;
        try
        {
            string? exePath = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                // Standalone single-file exe embeds the .NET runtime (> 80 MB)
                isStandalone = new FileInfo(exePath).Length > 80_000_000;
            }
        }
        catch
        {
            isStandalone = true;
        }

        var zipAssets = assets
            .Where(a => a.Name != null && a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (zipAssets.Count == 0) return null;

        if (isStandalone)
        {
            return zipAssets.FirstOrDefault(a => a.Name!.Contains("standalone", StringComparison.OrdinalIgnoreCase))
                   ?? zipAssets[0];
        }

        return zipAssets.FirstOrDefault(a =>
                   a.Name!.Contains("portable", StringComparison.OrdinalIgnoreCase) ||
                   a.Name!.Contains("framework-dependent", StringComparison.OrdinalIgnoreCase))
               ?? zipAssets[0];
    }

    private sealed class GitHubRelease
    {
        [JsonPropertyName("tag_name")]
        public string? TagName { get; set; }

        [JsonPropertyName("html_url")]
        public string? HtmlUrl { get; set; }

        [JsonPropertyName("assets")]
        public List<GitHubAsset>? Assets { get; set; }
    }

    private sealed class GitHubAsset
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("browser_download_url")]
        public string? BrowserDownloadUrl { get; set; }
    }
}
