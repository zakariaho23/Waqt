# Changelog

All notable changes to **Waqt** are documented in this file.

---

## [1.2.2] — 2027-01-01

### 🎨 Visual & Assets
- **Custom Prayer Time Icons**: Replaced the 6 vector icons in the Today timetable (`Fajr`, `Sunrise`, `Dhuhr`, `Asr`, `Maghrib`, `Isha`) with a cohesive set of custom high-resolution RGBA PNG icons (`Resources/Icons/*.png`, trimmed and downsampled from `2000×2000` to `256×256` with `HighQualityBicubic` scaling), rendered at `20×20` with distinct colors across both **Dark** and **Light** themes.

---

## [1.2.1] — 2027-01-01

### 🐛 Bug Fixes
- **Startup Render Crash (`UCEERR_MISSINGENDCOMMAND`)**: Fixed `MainContainer.BorderBrush` in `Views/MainWindow.xaml` where two `<GradientStop Color="...">` entries referenced `SolidColorBrush` dynamic resources instead of `Color` values. Replaced with `BorderBrush="{DynamicResource ShellBorderBrush}"` so Light, Dark, and System themes render cleanly without corrupting the WPF render channel.

---

## [1.2.0] — 2027-01-01

### ✨ New Features
- **Light, Dark & Follow Windows System Themes (`ThemeService`)**: Live theme switching across all 5 tabs (`Today`, `Qibla`, `Month`, `Adhkar`, `Settings`), Fluent styles, hero card, Qibla dial/map, and tray context menu without restarting. Includes a **Theme** selector in **Settings → Display** (`Dark`, `Light`, `Follow Windows System`) that syncs with `AppsUseLightTheme` and responds to live Windows theme changes via `SystemEvents.UserPreferenceChanged`.
- **Daily Adhkar & Dua Tab (`AdhkarService`)**: Added a dedicated **Adhkar** tab (5th bottom-nav tab) with authentic **Morning** (7), **After Salah** (8), and **Before Sleep** (5) collections featuring vocalized Arabic text, localized English/Turkish translations (auto-hidden in Arabic RTL mode), repetition badges, source references, and one-click Copy buttons.

---

## [1.1.7] — 2026-12-26

### ✨ New Features
- **Offline Prayer Calculation Fallback (`OfflinePrayerCalculator`)**: Pure C# astronomical prayer time calculator (Jean Meeus / PrayTimes two-pass solar equations, zero new NuGet packages). Automatically activates when both the disk cache and AlAdhan API are unavailable, without overwriting the disk cache so the next sync fetches live API data.
  - Supports all 6 calculation methods (`1` Karachi, `2` ISNA, `3` MWL, `4` Umm al-Qura with `+90m` / `+120m` in Ramadan, `5` Egyptian, `13` Diyanet with safety offsets) plus Standard and Hanafi Asr.
  - Includes **Angle-Based high-latitude fallback** for summer twilight and offline Hijri dates via `UmAlQuraCalendar`.
  - Displays a **Calculated** status badge (`Calculated` / `محسوب` / `Hesaplandı`) in the footer when using locally calculated timings.

---

## [1.1.6] — 2026-12-25

### ✨ Improvements
- **Settings Update Button**: Added an **Update** button directly below **Check for Updates** in Settings that appears only when a new release is available, stays hidden when up to date or on check errors, and stays synced with download progress.

### 🐛 Fixes & Code Quality
- **`PrayerEngineService` Diagnostics & Offset Fix**: Applied `PrayerType.Isha` minute offset to yesterday's Isha during pre-Fajr progress calculation, simplified `GetTomorrowFajrDateTime` (`??=`), `FindDaySchedule`, `FirePrayerEvents`, and `Tick` (`[^1]`), and added `StringComparison.Ordinal` in `PruneFiredSets`.
- **Compact Primary Button Padding**: Added `Padding="{TemplateBinding Padding}"` to `PrimaryCtaButtonStyle` in `Resources/Theme.xaml`.

---

## [1.1.5] — 2026-12-25

### ✨ New Features & Improvements
- **Qibla Compass Revamp**: Upgraded `QiblaService` to the **WGS-84 Vincenty inverse solver** with proper `N/S` & `E/W` hemisphere formatting (`FormatCoordinates`), `IsAtKaaba` detection, shortest-path unwrapped needle rotation, circular EMA smoothing for hardware compass sensors, accuracy/calibration warnings with an inline figure-8 guide, a real-time alignment proximity meter, a **72-tick precision dial**, a **Compass | Path Map** toggle plotting the true great-circle geodesic curve with **Open in Maps** (OpenStreetMap), and one-click **Detect** location support — localized across English, Arabic (RTL), and Turkish.
- **Sensor Lifecycle & Power Efficiency**: Hardware compass `ReadingChanged` now only subscribes while the Qibla tab is open and visible, unsubscribing on tab switch, hide, and close.

### 🐛 Bug Fixes
- **Monthly Tab Crash (`MultiDataTrigger`)**: Fixed an `InvalidOperationException` (`Must have non-null value for 'Binding'`) in `MonthlyDayRowStyle` in `Resources/Theme.xaml` by replacing `Property="IsMouseOver"` with `Binding="{Binding IsMouseOver, RelativeSource={RelativeSource Self}}"`.
- **Qibla Proximity Label Spacing**: Added `LastChildFill="False"` on the alignment meter header `DockPanel` so the label and percentage align cleanly at opposite edges.

---

## [1.1.4] — 2026-12-25

### ✨ Improvements & Polish
- **Reopen to Today Tab**: Reopening Waqt after closing/hiding the flyout now automatically resets to the **Today** tab (`ShowFlyout(resetToHome: true)`), while tray right-click → **Settings** still opens Settings directly.
- **Fluent Polish (Qibla, Monthly & Settings)**: Added reusable Fluent styles in `Resources/Theme.xaml` (`SettingsSectionCardStyle`, `SectionHeaderLabelStyle`, `AccentOutlineButtonStyle`, `SubtleSecondaryButtonStyle`, `PrimaryCtaButtonStyle`, `MonthlyDayRowStyle`) and applied consistent card depth, button styles, hover/active states, and spacing across all three tabs.
- **Monthly Auto-Scroll & Tabular Alignment**: Opening the Monthly (Imsakiyah) tab now automatically scrolls to center **Today's** row, with tabular numerals across all six prayer time columns and a rounded header bar.
- **Qibla No-Scroll Fit**: Tightened Qibla card and control spacing so the compass, angle readout, and heading calibration fit cleanly inside the `404×656` flyout.

---

## [1.1.3] — 2026-12-25

### 🎨 UI Polish
- **Today Dashboard Fluent Refinement**: Adjusted the tray flyout to `404×656` so the Hero countdown, 6 prayer rows, Daily Verse card, and footer fit cleanly without scrolling in normal view.
- **Prayer Row Hover & Active States**: Added `PrayerRowCardStyle` (`IsMouseOver` hover highlights and `Tag="Next"` active row styling) in `Resources/Theme.xaml` and refactored `UpdatePrayerRow` so hover states stay responsive on every row.
- **Hero & Daily Verse Cards**: Refined Hero card top-edge border highlight, spacing, and tabular countdown proportions, and tightened the Daily Verse card with `DashboardCardStyle`.

---

## [1.1.2] — 2026-12-02

### 🎨 Visual & Assets
- **Updated App Icon**: Replaced `app.ico` with the updated multi-resolution icon across the executable, system tray, window, and Windows installer.

---

## [1.1.1] — 2026-12-02

### 🐛 Bug Fixes
- **System Tray Icon on Windows Startup**: Fixed an issue where launching `Waqt.exe --startup` at Windows login ran the process in the background without showing the tray icon (`TrayIcon.ForceCreate(enablesEfficiencyMode: false)` + default `IconSource` on `TrayIcon` in `MainWindow`).

---

## [1.1.0] — 2026-11-29

### ✨ New Features
- **Windows Installer (`Waqt-Setup-win-x64.exe`)**: Added an Inno Setup 6 installer script (`installer/WaqtSetup.iss`) with per-user install (no admin UAC required), Start Menu shortcut (`AppUserModelID`), optional desktop shortcut, optional Windows auto-startup, and clean Apps & Features uninstaller. Updated GitHub Actions CI to automatically build and attach the installer to every release.
- **In-App Auto-Updater (`UpdateService`)**: Checks GitHub Releases silently on startup and manually from **Settings → System Integration**. Shows a live update banner with download percentage, matches Standalone vs. Portable `.zip` builds automatically, swaps `Waqt.exe` cleanly, and restarts.
- **Multi-Language + RTL Support (`LocalizationService`)**: Live switching between **English**, **Arabic (العربية — full Right-to-Left layout)**, and **Turkish (Türkçe)** without restarting, while keeping the Qibla compass dial and numeric countdowns properly oriented.
- **Built-In Muezzin Selector (`MuezzinService`)**: Choose from **Built-in Harmonic Chime**, **Makkah al-Mukarramah**, **Madinah al-Munawwarah**, **Al-Aqsa / Levantine Style**, **Mishary Rashid Alafasy**, **Fajr Athan**, or a **Custom Audio File**. Recitations download and cache locally in `%LocalAppData%\Waqt\athans` for offline use, with an automatic **Fajr Athan** toggle.
- **Gentle Fade-In Athan & Notification Controls**: Athan audio smoothly fades in from `10%` to your target volume over 5 seconds. Windows toast notifications now include **Stop Athan** and **Mute** action buttons directly on the banner.
- **Media Auto-Pause & Active Call Awareness (`MediaAndCallService`)**: Automatically pauses playing media (Spotify, browsers, YouTube, etc.) when Athan begins and resumes it once Athan ends or is stopped. Detects active microphone/call sessions (Zoom, Teams, Discord, Meet) and switches to toast-only silent mode during calls.
- **Customizable Global Hotkey (`GlobalHotkeyService`)**: Toggle Waqt open or closed from anywhere in Windows using **`Alt + Shift + W`** (customizable in Settings with live conflict detection if a shortcut is already taken by another app).
- **Travel Auto-Detection**: Silently detects city changes on startup and displays a non-intrusive banner (*"Moved to \<City\>, \<Country\>?"*) with one-click **Switch City** or **Dismiss**.

### 🐛 Bug Fixes & Improvements
- **ComboBox Dropdown Layout**: Fixed `ComboBox` `ControlTemplate` in `Resources/Theme.xaml` so the dropdown toggle spans full width and selected text is clipped cleanly away from the chevron arrow.
- **First-Launch Window Activation**: Fixed `InvalidOperationException` (`Cannot call DragMove or Activate before a Window is shown`) by calling `Show()` on the first `ShowFlyout()`.
- **Startup Initialization Guard**: Guarded `CmbLanguage_SelectionChanged` and `CmbMuezzin_SelectionChanged` against firing during `InitializeComponent()` before settings are loaded.
- **Code Quality**: Resolved Roslynator and `.NET` analyzer diagnostics (`IDE0161`, `IDE0028`, `IDE0300`, `RCS1163`) across `MainWindow.xaml.cs` and `PrayerEngineService.cs`.

---

## [1.0.1] — 2026-11-29

### 🐛 Bug Fixes
- **Pre-Prayer Reminder**: Added `TrayIcon.ShowNotification` fallback when UWP `ToastContentBuilder` fails on unpackaged `.exe` builds, plus a gentle 2-second harmonic chime on pre-reminders.
- **Windows Auto-Startup**: Properly quoted the executable path in `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` with `--startup`, ensured Task Manager's `StartupApproved\Run` state is enabled, and synced the path on launch.
- **First-Click Launch**: Opening `Waqt.exe` manually now opens the flyout immediately on the first launch, while `--startup` launches quietly in the system tray.

---

## [1.0.0] — 2026-11-20

### 🎉 Initial Release
- Windows 11 Fluent 2 system tray prayer times utility with live countdown hero card, 6 daily prayer rows, interactive Qibla compass, 30-day Monthly Imsakiyah timetable with clipboard export, Daily Quran Ayah card, custom Athan audio, and local mosque minute calibration.
