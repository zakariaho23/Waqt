using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.Win32;
using Windows.Media.Control;

namespace Waqt.Services;

/// <summary>
/// Provides Windows media session auto-pause/resume during Athan playback
/// and active call/microphone detection to avoid interrupting meetings.
/// </summary>
public sealed class MediaAndCallService
{
    private const string MicConsentKey = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";

    private readonly HashSet<string> _pausedSessionIds = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Returns true if any application on Windows is currently using the microphone
    /// (indicating an active Zoom/Teams/Discord/Meet call or recording).
    /// </summary>
    public bool IsMicrophoneInUse()
    {
        try
        {
            using RegistryKey? root = Registry.CurrentUser.OpenSubKey(MicConsentKey, false);
            if (root == null) return false;

            if (HasActiveMicSubkey(root))
            {
                return true;
            }

            using RegistryKey? nonPackaged = root.OpenSubKey("NonPackaged", false);
            if (nonPackaged != null && HasActiveMicSubkey(nonPackaged))
            {
                return true;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[MediaAndCallService] Mic check failed: {ex.Message}");
        }

        return false;
    }

    private static bool HasActiveMicSubkey(RegistryKey parent)
    {
        foreach (string subName in parent.GetSubKeyNames())
        {
            if (subName.Equals("NonPackaged", StringComparison.OrdinalIgnoreCase)) continue;
            if (subName.Contains("Waqt", StringComparison.OrdinalIgnoreCase)) continue;

            try
            {
                using RegistryKey? sub = parent.OpenSubKey(subName, false);
                if (sub == null) continue;

                object? startObj = sub.GetValue("LastUsedTimeStart");
                object? stopObj = sub.GetValue("LastUsedTimeStop");

                if (startObj is long start && start > 0 && stopObj is long stop && stop == 0)
                {
                    return true;
                }
            }
            catch
            {
                // Skip inaccessible subkeys
            }
        }

        return false;
    }

    /// <summary>
    /// Pauses any currently playing Windows media sessions (Spotify, browsers, YouTube, etc.)
    /// and remembers them so they can be resumed once Athan ends.
    /// </summary>
    public async Task PauseActiveMediaAsync()
    {
        _pausedSessionIds.Clear();

        try
        {
            GlobalSystemMediaTransportControlsSessionManager manager =
                await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();

            foreach (GlobalSystemMediaTransportControlsSession session in manager.GetSessions())
            {
                string appId = session.SourceAppUserModelId ?? string.Empty;
                if (appId.Contains("Waqt", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                GlobalSystemMediaTransportControlsSessionPlaybackInfo? playbackInfo = session.GetPlaybackInfo();
                if (playbackInfo?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                {
                    bool paused = await session.TryPauseAsync();
                    if (paused && !string.IsNullOrEmpty(appId))
                    {
                        _pausedSessionIds.Add(appId);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[MediaAndCallService] Pause media failed: {ex.Message}");
        }
    }

    /// <summary>
    /// Resumes any media sessions that were previously paused by Waqt.
    /// </summary>
    public async Task ResumePausedMediaAsync()
    {
        if (_pausedSessionIds.Count == 0) return;

        try
        {
            GlobalSystemMediaTransportControlsSessionManager manager =
                await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();

            foreach (GlobalSystemMediaTransportControlsSession session in manager.GetSessions())
            {
                string appId = session.SourceAppUserModelId ?? string.Empty;
                if (!_pausedSessionIds.Contains(appId))
                {
                    continue;
                }

                GlobalSystemMediaTransportControlsSessionPlaybackInfo? playbackInfo = session.GetPlaybackInfo();
                if (playbackInfo?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused)
                {
                    await session.TryPlayAsync();
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[MediaAndCallService] Resume media failed: {ex.Message}");
        }
        finally
        {
            _pausedSessionIds.Clear();
        }
    }
}
