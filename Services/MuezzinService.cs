using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Waqt.Models;

namespace Waqt.Services;

public sealed record MuezzinPreset(string Id, string DisplayName, string? DownloadUrl);

/// <summary>
/// Manages built-in Muezzin Athan recitations with automatic local caching
/// in %LocalAppData%\Waqt\athans so recitations work offline after first download.
/// </summary>
public sealed class MuezzinService
{
    public const string ChimeId = "chime";
    public const string CustomId = "custom";
    public const string FajrMakkahId = "fajr_makkah";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    public static IReadOnlyList<MuezzinPreset> Presets { get; } =
    [
        new(ChimeId, "Built-in Harmonic Chime (Offline)", null),
        new("makkah", "Makkah al-Mukarramah (Masjid al-Haram)", "https://www.islamcan.com/audio/adhan/azan1.mp3"),
        new("madinah", "Madinah al-Munawwarah (Masjid an-Nabawi)", "https://www.islamcan.com/audio/adhan/azan2.mp3"),
        new("aqsa", "Al-Aqsa / Levantine Style", "https://www.islamcan.com/audio/adhan/azan3.mp3"),
        new("alafasy", "Mishary Rashid Alafasy", "https://www.islamcan.com/audio/adhan/azan11.mp3"),
        new(FajrMakkahId, "Fajr Athan (As-Salatu Khayrun Min an-Nawm)", "https://www.islamcan.com/audio/adhan/azan20.mp3"),
        new(CustomId, "Custom Audio File (.mp3 / .wav)", null)
    ];

    public static string ResolveEffectiveId(AppSettings settings)
    {
        if (!string.IsNullOrWhiteSpace(settings.SelectedMuezzin))
        {
            return settings.SelectedMuezzin;
        }

        if (!string.IsNullOrWhiteSpace(settings.CustomAthanFilePath) && File.Exists(settings.CustomAthanFilePath))
        {
            return CustomId;
        }

        return ChimeId;
    }

    public static string GetCacheDirectory()
    {
        return Path.Combine(AppSettings.GetAppDataPath(), "athans");
    }

    public static string GetCachedFilePath(string presetId)
    {
        return Path.Combine(GetCacheDirectory(), $"{presetId}.mp3");
    }

    public static bool IsCached(string presetId)
    {
        if (presetId is ChimeId or CustomId) return true;
        string path = GetCachedFilePath(presetId);
        return File.Exists(path) && new FileInfo(path).Length > 10_000;
    }

    /// <summary>
    /// Resolves the local file path to play for the current Muezzin setting (downloading and caching if needed).
    /// Returns null to fall back to the built-in harmonic chime.
    /// </summary>
    public async Task<string?> EnsureAthanAudioPathAsync(AppSettings settings, PrayerType? prayerType = null)
    {
        string targetId = ResolveEffectiveId(settings);

        if (targetId == ChimeId)
        {
            return null;
        }

        if (targetId == CustomId)
        {
            return !string.IsNullOrWhiteSpace(settings.CustomAthanFilePath) && File.Exists(settings.CustomAthanFilePath)
                ? settings.CustomAthanFilePath
                : null;
        }

        // Automatically use dedicated Fajr Athan at Fajr time when enabled
        if (prayerType == PrayerType.Fajr && settings.UseFajrAthan)
        {
            targetId = FajrMakkahId;
        }

        MuezzinPreset? preset = Presets.FirstOrDefault(p => p.Id.Equals(targetId, StringComparison.OrdinalIgnoreCase));
        if (preset == null || string.IsNullOrWhiteSpace(preset.DownloadUrl))
        {
            return null;
        }

        string cachedPath = GetCachedFilePath(preset.Id);
        if (File.Exists(cachedPath) && new FileInfo(cachedPath).Length > 10_000)
        {
            return cachedPath;
        }

        try
        {
            Directory.CreateDirectory(GetCacheDirectory());
            byte[] bytes = await Http.GetByteArrayAsync(preset.DownloadUrl);
            if (bytes.Length > 10_000)
            {
                await File.WriteAllBytesAsync(cachedPath, bytes);
                return cachedPath;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[MuezzinService] Could not download {preset.Id}: {ex.Message}");
        }

        return null;
    }
}
