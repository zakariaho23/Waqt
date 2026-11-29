using System;
using Microsoft.Win32;

namespace Waqt.Services
{
    public static class StartupService
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        private const string AppName = "Waqt";
        private const string LegacyAppName = "PrayerTray";

        public static bool IsStartupEnabled()
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey, false);
            if (key == null)
            {
                return false;
            }

            object? value = key.GetValue(AppName);
            if (value == null)
            {
                return false;
            }

            // Also verify Windows Task Manager hasn't disabled the startup entry
            try
            {
                using RegistryKey? approvedKey = Registry.CurrentUser.OpenSubKey(StartupApprovedKey, false);
                if (approvedKey?.GetValue(AppName) is byte[] bytes && bytes.Length >= 1)
                {
                    // Byte 0: 0x02 or 0x06 = enabled; 0x03 = disabled
                    if (bytes[0] == 0x03)
                    {
                        return false;
                    }
                }
            }
            catch
            {
                // Ignore if StartupApproved key doesn't exist
            }

            return true;
        }

        public static void SetStartupEnabled(bool enabled)
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey, true);
            if (key == null)
            {
                return;
            }

            // Always clean up the legacy "PrayerTray" registry value if it exists
            try
            {
                if (key.GetValue(LegacyAppName) != null)
                {
                    key.DeleteValue(LegacyAppName, false);
                }
            }
            catch
            {
                // Ignore registry cleanup errors
            }

            if (enabled)
            {
                string? exePath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exePath))
                {
                    // Always quote path so spaces (e.g. "Program Files") never break Windows startup,
                    // and pass --startup so it starts quietly in the tray on boot.
                    key.SetValue(AppName, $"\"{exePath}\" --startup");
                }

                // Ensure Windows Task Manager StartupApproved state is Enabled (0x02)
                try
                {
                    using RegistryKey? approvedKey = Registry.CurrentUser.CreateSubKey(StartupApprovedKey, true);
                    approvedKey?.SetValue(AppName, new byte[] { 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 }, RegistryValueKind.Binary);
                }
                catch
                {
                    // Ignore StartupApproved errors
                }
            }
            else
            {
                key.DeleteValue(AppName, false);
            }
        }
    }
}
