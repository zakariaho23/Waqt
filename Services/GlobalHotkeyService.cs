using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace Waqt.Services;

/// <summary>
/// Manages a system-wide Windows global hotkey using Win32 RegisterHotKey/UnregisterHotKey
/// and detects conflicts when a shortcut is already claimed by another application.
/// </summary>
public sealed class GlobalHotkeyService : IDisposable
{
    private const int WmHotkey = 0x0312;
    private const int HotkeyId = 0x5751; // "WQ"
    private const int ErrorHotkeyAlreadyRegistered = 1409;

    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModWin = 0x0008;
    private const uint ModNoRepeat = 0x4000;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    public event Action? OnHotkeyPressed;

    private IntPtr _hwnd = IntPtr.Zero;
    private HwndSource? _hwndSource;
    private bool _isRegistered;

    public ModifierKeys CurrentModifiers { get; private set; } = ModifierKeys.Alt | ModifierKeys.Shift;
    public Key CurrentKey { get; private set; } = Key.W;

    public void Attach(Window window)
    {
        if (_hwnd != IntPtr.Zero) return;

        var helper = new WindowInteropHelper(window);
        _hwnd = helper.EnsureHandle();
        _hwndSource = HwndSource.FromHwnd(_hwnd);
        _hwndSource?.AddHook(WndProc);
    }

    public (bool Success, string? ErrorMessage) Register(ModifierKeys modifiers, Key key)
    {
        if (_hwnd == IntPtr.Zero)
        {
            return (false, "Window handle is not initialized.");
        }

        if (modifiers == ModifierKeys.None)
        {
            return (false, "Please include at least one modifier key (Ctrl, Alt, or Shift).");
        }

        if (key == Key.None || IsModifierOnlyKey(key))
        {
            return (false, "Please press a non-modifier key along with your modifiers.");
        }

        uint fsModifiers = ToWin32Modifiers(modifiers) | ModNoRepeat;
        uint vk = (uint)KeyInterop.VirtualKeyFromKey(key);

        bool wasRegistered = _isRegistered;
        ModifierKeys prevMods = CurrentModifiers;
        Key prevKey = CurrentKey;

        Unregister();

        if (RegisterHotKey(_hwnd, HotkeyId, fsModifiers, vk))
        {
            _isRegistered = true;
            CurrentModifiers = modifiers;
            CurrentKey = key;
            return (true, null);
        }

        int err = Marshal.GetLastWin32Error();

        // Restore previous hotkey if one was active so the user doesn't lose it
        if (wasRegistered)
        {
            uint prevFs = ToWin32Modifiers(prevMods) | ModNoRepeat;
            uint prevVk = (uint)KeyInterop.VirtualKeyFromKey(prevKey);
            if (RegisterHotKey(_hwnd, HotkeyId, prevFs, prevVk))
            {
                _isRegistered = true;
                CurrentModifiers = prevMods;
                CurrentKey = prevKey;
            }
        }

        string message = err == ErrorHotkeyAlreadyRegistered
            ? $"{FormatHotkey(modifiers, key)} is already taken by another app in Windows. Please pick a different shortcut."
            : $"Could not register {FormatHotkey(modifiers, key)} (Windows error {err}).";

        return (false, message);
    }

    public void Unregister()
    {
        if (_isRegistered && _hwnd != IntPtr.Zero)
        {
            UnregisterHotKey(_hwnd, HotkeyId);
            _isRegistered = false;
        }
    }

    public static bool IsModifierOnlyKey(Key key)
    {
        return key is Key.LeftCtrl or Key.RightCtrl
            or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift
            or Key.LWin or Key.RWin
            or Key.System;
    }

    public static string FormatHotkey(ModifierKeys modifiers, Key key)
    {
        var parts = new List<string>();
        if (modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(key.ToString());
        return string.Join(" + ", parts);
    }

    public static string SerializeModifiers(ModifierKeys modifiers)
    {
        var parts = new List<string>();
        if (modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        return string.Join("+", parts);
    }

    public static ModifierKeys ParseModifiers(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return ModifierKeys.Alt | ModifierKeys.Shift;

        ModifierKeys result = ModifierKeys.None;
        foreach (string token in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (token.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) ||
                token.Equals("Control", StringComparison.OrdinalIgnoreCase))
            {
                result |= ModifierKeys.Control;
            }
            else if (token.Equals("Alt", StringComparison.OrdinalIgnoreCase))
            {
                result |= ModifierKeys.Alt;
            }
            else if (token.Equals("Shift", StringComparison.OrdinalIgnoreCase))
            {
                result |= ModifierKeys.Shift;
            }
            else if (token.Equals("Win", StringComparison.OrdinalIgnoreCase) ||
                     token.Equals("Windows", StringComparison.OrdinalIgnoreCase))
            {
                result |= ModifierKeys.Windows;
            }
        }

        return result == ModifierKeys.None ? (ModifierKeys.Alt | ModifierKeys.Shift) : result;
    }

    public static Key ParseKey(string? keyText)
    {
        if (!string.IsNullOrWhiteSpace(keyText) && Enum.TryParse<Key>(keyText.Trim(), true, out Key parsed))
        {
            return parsed;
        }
        return Key.W;
    }

    private static uint ToWin32Modifiers(ModifierKeys modifiers)
    {
        uint fs = 0;
        if (modifiers.HasFlag(ModifierKeys.Control)) fs |= ModControl;
        if (modifiers.HasFlag(ModifierKeys.Alt)) fs |= ModAlt;
        if (modifiers.HasFlag(ModifierKeys.Shift)) fs |= ModShift;
        if (modifiers.HasFlag(ModifierKeys.Windows)) fs |= ModWin;
        return fs;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            OnHotkeyPressed?.Invoke();
            handled = true;
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Unregister();
        _hwndSource?.RemoveHook(WndProc);
        _hwndSource = null;
        _hwnd = IntPtr.Zero;
    }
}
