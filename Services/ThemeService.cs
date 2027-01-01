using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace Waqt.Services;

/// <summary>
/// Manages live Dark, Light, and Windows 11 System-aware theming using WPF DynamicResource
/// dictionaries so all 5 tabs, styles, and the tray context menu update instantly without restart.
/// </summary>
public static class ThemeService
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string AppsUseLightThemeValue = "AppsUseLightTheme";

    private static ResourceDictionary? _activeThemeDict;
    private static bool _listeningToSystem;

    public static string CurrentMode { get; private set; } = "dark";
    public static bool IsLight { get; private set; }

    public static event Action? OnThemeChanged;

    public static void ApplyTheme(string? mode)
    {
        CurrentMode = mode?.ToLowerInvariant() switch
        {
            "light" => "light",
            "system" => "system",
            _ => "dark"
        };

        bool useLight = CurrentMode == "light" || (CurrentMode == "system" && IsWindowsAppsLightTheme());
        IsLight = useLight;

        if (CurrentMode == "system" && !_listeningToSystem)
        {
            SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;
            _listeningToSystem = true;
        }
        else if (CurrentMode != "system" && _listeningToSystem)
        {
            SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
            _listeningToSystem = false;
        }

        if (System.Windows.Application.Current == null) return;

        var merged = System.Windows.Application.Current.Resources.MergedDictionaries;

        // Swap WPF-UI base dictionary so built-in controls (ComboBox, Slider, TextBox, ScrollBar) match
        string targetWpfUi = useLight
            ? "pack://application:,,,/Wpf.Ui;component/resources/theme/light.xaml"
            : "pack://application:,,,/Wpf.Ui;component/resources/theme/dark.xaml";

        for (int i = 0; i < merged.Count; i++)
        {
            var src = merged[i].Source?.OriginalString;
            if (src != null && (src.EndsWith("/theme/dark.xaml", StringComparison.OrdinalIgnoreCase) ||
                                src.EndsWith("/theme/light.xaml", StringComparison.OrdinalIgnoreCase)))
            {
                if (!src.Equals(targetWpfUi, StringComparison.OrdinalIgnoreCase))
                {
                    merged[i] = new ResourceDictionary { Source = new Uri(targetWpfUi, UriKind.Absolute) };
                }
                break;
            }
        }

        var dict = BuildPaletteDictionary(useLight);

        if (_activeThemeDict != null)
        {
            merged.Remove(_activeThemeDict);
        }
        merged.Add(dict);
        _activeThemeDict = dict;

        OnThemeChanged?.Invoke();
    }

    public static void StopListening()
    {
        if (_listeningToSystem)
        {
            SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
            _listeningToSystem = false;
        }
    }

    public static bool IsWindowsAppsLightTheme()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeKey, false);
            object? val = key?.GetValue(AppsUseLightThemeValue);
            if (val is int intVal) return intVal == 1;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[ThemeService] Could not read Windows theme registry: {ex.Message}");
        }
        return false;
    }

    public static Brush GetBrush(string key, string fallbackHex = "#00D2B4")
    {
        if (System.Windows.Application.Current?.TryFindResource(key) is Brush b)
        {
            return b;
        }
        return new SolidColorBrush((Color)ColorConverter.ConvertFromString(fallbackHex));
    }

    private static void OnSystemPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (CurrentMode != "system") return;
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color)
        {
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                if (CurrentMode == "system" && IsWindowsAppsLightTheme() != IsLight)
                {
                    ApplyTheme("system");
                }
            });
        }
    }

    private static ResourceDictionary BuildPaletteDictionary(bool light)
    {
        var d = new ResourceDictionary();

        void SetBrush(string key, string hex) =>
            d[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));

        void SetColor(string key, string hex) =>
            d[key] = (Color)ColorConverter.ConvertFromString(hex);

        if (light)
        {
            SetColor("WindowCanvasColor", "#F3F6FA");
            SetColor("ElevatedCardColor", "#FFFFFF");
            SetColor("HoverSurfaceColor", "#EDF2F7");
            SetColor("ActiveCardColor", "#E6F7F4");
            SetColor("HairlineBorderColor", "#DCE3EC");
            SetColor("AccentCyanColor", "#008E7A");
            SetColor("PrimaryTextColor", "#0F172A");
            SetColor("SecondaryTextColor", "#475569");
            SetColor("DimmedTextColor", "#64748B");
            SetColor("SuccessGreenColor", "#059669");
            SetColor("CardBorderColor", "#CBD5E1");
            SetColor("ErrorRedColor", "#DC2626");
            SetColor("SliderTrackColor", "#DCE3EC");
            SetColor("GoldColor", "#B45309");

            SetBrush("WindowCanvasBrush", "#F3F6FA");
            SetBrush("NavBarBgBrush", "#E9EEF5");
            SetBrush("ElevatedCardBrush", "#FFFFFF");
            SetBrush("HoverSurfaceBrush", "#EDF2F7");
            SetBrush("ActiveCardBrush", "#E6F7F4");
            SetBrush("ActiveCardHoverBrush", "#D2F1EC");
            SetBrush("SubtleSurfaceBrush", "#EBF0F6");
            SetBrush("HairlineBorderBrush", "#DCE3EC");
            SetBrush("CardBorderBrush", "#CBD5E1");
            SetBrush("PrimaryTextBrush", "#0F172A");
            SetBrush("SecondaryTextBrush", "#475569");
            SetBrush("MutedBodyTextBrush", "#334155");
            SetBrush("DimmedTextBrush", "#64748B");
            SetBrush("AccentCyanBrush", "#008E7A");
            SetBrush("AccentCyanHoverBrush", "#00A38D");
            SetBrush("AccentCyanPressedBrush", "#007565");
            SetBrush("AccentCyanDimBrush", "#DDF4F0");
            SetBrush("AccentCyanBorderBrush", "#9ADCD1");
            SetBrush("NavActiveBgBrush", "#DDF4F0");
            SetBrush("SliderTrackBrush", "#DCE3EC");
            SetBrush("ErrorRedBrush", "#DC2626");
            SetBrush("GoldBrush", "#B45309");
            SetBrush("SuccessGreenBrush", "#059669");
            SetBrush("PrimaryButtonFgBrush", "#FFFFFF");
            SetBrush("ShellBorderBrush", "#CBD5E1");
            SetBrush("MapCanvasBgBrush", "#E9EEF5");

            d["HeroBackgroundBrush"] = new LinearGradientBrush(
                (Color)ColorConverter.ConvertFromString("#FFFFFF"),
                (Color)ColorConverter.ConvertFromString("#E9F6F3"),
                new Point(0, 0), new Point(1, 1));
            d["HeroBorderBrush"] = new LinearGradientBrush(
                (Color)ColorConverter.ConvertFromString("#9ADCD1"),
                (Color)ColorConverter.ConvertFromString("#CFE8E4"),
                new Point(0, 0), new Point(0, 1));
            d["CompassDialFillBrush"] = new RadialGradientBrush(
                (Color)ColorConverter.ConvertFromString("#FFFFFF"),
                (Color)ColorConverter.ConvertFromString("#E8EEF5"));
            d["ShellShadowOpacity"] = 0.25;
        }
        else
        {
            SetColor("WindowCanvasColor", "#0B0F17");
            SetColor("ElevatedCardColor", "#121824");
            SetColor("HoverSurfaceColor", "#1A2232");
            SetColor("ActiveCardColor", "#0E232B");
            SetColor("HairlineBorderColor", "#1E2638");
            SetColor("AccentCyanColor", "#00D2B4");
            SetColor("PrimaryTextColor", "#F8FAFC");
            SetColor("SecondaryTextColor", "#94A3B8");
            SetColor("DimmedTextColor", "#64748B");
            SetColor("SuccessGreenColor", "#10B981");
            SetColor("CardBorderColor", "#263349");
            SetColor("ErrorRedColor", "#EF4444");
            SetColor("SliderTrackColor", "#1A2232");
            SetColor("GoldColor", "#F59E0B");

            SetBrush("WindowCanvasBrush", "#0B0F17");
            SetBrush("NavBarBgBrush", "#0E131E");
            SetBrush("ElevatedCardBrush", "#121824");
            SetBrush("HoverSurfaceBrush", "#182132");
            SetBrush("ActiveCardBrush", "#0E232B");
            SetBrush("ActiveCardHoverBrush", "#122C36");
            SetBrush("SubtleSurfaceBrush", "#161F30");
            SetBrush("HairlineBorderBrush", "#1E2638");
            SetBrush("CardBorderBrush", "#263349");
            SetBrush("PrimaryTextBrush", "#F8FAFC");
            SetBrush("SecondaryTextBrush", "#94A3B8");
            SetBrush("MutedBodyTextBrush", "#CBD5E1");
            SetBrush("DimmedTextBrush", "#64748B");
            SetBrush("AccentCyanBrush", "#00D2B4");
            SetBrush("AccentCyanHoverBrush", "#1DE4C6");
            SetBrush("AccentCyanPressedBrush", "#00B398");
            SetBrush("AccentCyanDimBrush", "#14343F");
            SetBrush("AccentCyanBorderBrush", "#1D4A59");
            SetBrush("NavActiveBgBrush", "#0F2830");
            SetBrush("SliderTrackBrush", "#1A2232");
            SetBrush("ErrorRedBrush", "#EF4444");
            SetBrush("GoldBrush", "#F59E0B");
            SetBrush("SuccessGreenBrush", "#10B981");
            SetBrush("PrimaryButtonFgBrush", "#0B0F17");
            SetBrush("ShellBorderBrush", "#253046");
            SetBrush("MapCanvasBgBrush", "#0A0F18");

            d["HeroBackgroundBrush"] = new LinearGradientBrush(
                (Color)ColorConverter.ConvertFromString("#112632"),
                (Color)ColorConverter.ConvertFromString("#0B1720"),
                new Point(0, 0), new Point(1, 1));
            d["HeroBorderBrush"] = new LinearGradientBrush(
                (Color)ColorConverter.ConvertFromString("#245366"),
                (Color)ColorConverter.ConvertFromString("#132936"),
                new Point(0, 0), new Point(0, 1));
            d["CompassDialFillBrush"] = new RadialGradientBrush(
                (Color)ColorConverter.ConvertFromString("#162032"),
                (Color)ColorConverter.ConvertFromString("#0D1420"));
            d["ShellShadowOpacity"] = 0.78;
        }

        return d;
    }
}
