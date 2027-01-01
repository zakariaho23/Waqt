using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using Waqt.Models;
using Waqt.Services;
using DailyVerseService = Waqt.Services.DailyVerseService;

namespace Waqt.Views;

public partial class MainWindow : Window
{
    private enum AppTab
        {
            Today,
            Qibla,
            Monthly,
            Adhkar,
            Settings
        }

        // ───────────────────────── UI Element Accessors ─────────────────────────
        private Slider? SliderHeading => (Slider?)FindName("sliderHeading");
        private Border? BadgeQiblaAlignment => (Border?)FindName("badgeQiblaAlignment");
        private TextBlock? TxtTurnGuidance => (TextBlock?)FindName("txtTurnGuidance");
        private TextBlock? TxtCurrentHeading => (TextBlock?)FindName("txtCurrentHeading");
        private TextBlock? TxtVerseCopyFeedback => (TextBlock?)FindName("txtVerseCopyFeedback");
        private Border? BannerUpdateAvailable => (Border?)FindName("bannerUpdateAvailable");
        private TextBlock? TxtUpdateBannerText => (TextBlock?)FindName("txtUpdateBannerText");
        private Button? BtnUpdateNow => (Button?)FindName("btnUpdateNow");
        private Button? BtnSettingsUpdateNow => (Button?)FindName("btnSettingsUpdateNow");
        private TextBlock? TxtAppVersion => (TextBlock?)FindName("txtAppVersion");
        private TextBlock? TxtUpdateStatus => (TextBlock?)FindName("txtUpdateStatus");
        private Button? BtnCheckUpdates => (Button?)FindName("btnCheckUpdates");
        private CheckBox? ChkAutoPauseMedia => (CheckBox?)FindName("chkAutoPauseMedia");
        private CheckBox? ChkAutoResumeMedia => (CheckBox?)FindName("chkAutoResumeMedia");
        private CheckBox? ChkSilentDuringCalls => (CheckBox?)FindName("chkSilentDuringCalls");
        private CheckBox? ChkGlobalHotkey => (CheckBox?)FindName("chkGlobalHotkey");
        private TextBox? TxtHotkeyBox => (TextBox?)FindName("txtHotkeyBox");
        private TextBlock? TxtHotkeyStatus => (TextBlock?)FindName("txtHotkeyStatus");
        private ComboBox? CmbMuezzin => (ComboBox?)FindName("cmbMuezzin");
        private TextBlock? TxtMuezzinStatus => (TextBlock?)FindName("txtMuezzinStatus");
        private CheckBox? ChkUseFajrAthan => (CheckBox?)FindName("chkUseFajrAthan");
        private ComboBox? CmbLanguage => (ComboBox?)FindName("cmbLanguage");
        private ComboBox? CmbTheme => (ComboBox?)FindName("cmbTheme");
        private Border? BannerTravelDetected => (Border?)FindName("bannerTravelDetected");
        private TextBlock? TxtTravelBannerText => (TextBlock?)FindName("txtTravelBannerText");
        private Button? BtnApplyTravel => (Button?)FindName("btnApplyTravel");
        private CheckBox? ChkTravelAutoDetect => (CheckBox?)FindName("chkTravelAutoDetect");

        // ───────────────────────── Fields ─────────────────────────
        private readonly AlAdhanService _alAdhanService = new();
        private readonly PrayerEngineService _prayerEngine = new();
        private readonly NotificationAndAudioService _notificationService = new();
        private readonly LocationDatabaseService _locationDb = new();
        private readonly UpdateService _updateService = new();
        private readonly MediaAndCallService _mediaAndCallService = new();
        private readonly GlobalHotkeyService _hotkeyService = new();
        private readonly MuezzinService _muezzinService = new();
        private readonly AppSettings _settings;

        private (string Country, string City)? _detectedTravelLocation;
        private string? _dismissedTravelCity;

        private ModifierKeys _pendingModifiers = ModifierKeys.Alt | ModifierKeys.Shift;
        private Key _pendingKey = Key.W;

        private UpdateCheckResult? _availableUpdate;
        private bool _isUpdating = false;

        private List<string> _allCountries = [];
        private List<string> _currentCountryCities = [];
        private MonthlySchedule? _currentMonth;
        private bool _isFilteringLocation = false;

        private bool _isPinned = false;
        private bool _hasShownOnce = false;
        private AppTab _currentTab = AppTab.Today;
        private AdhkarCategory _currentAdhkarCategory = AdhkarCategory.Morning;
        private bool _isFileDialogOpen = false;
        private bool _isSyncing = false;

        private double _calculatedQiblaBearing = 0.0;
        private double _currentHeading = 0.0;
        private double _displayedNeedleAngle = 0.0;
        private double? _smoothedHeadingSin;
        private double? _smoothedHeadingCos;
        private bool _isUpdatingHeadingFromSensor = false;
        private bool _isCompassSubscribed = false;
        private bool _isQiblaMapMode = false;
        private bool _qiblaTicksBuilt = false;
        private bool _qiblaHasValidCoords = false;
        private bool _qiblaIsAtKaaba = false;
        private double? _qiblaActiveLat;
        private double? _qiblaActiveLon;
        private string? _qiblaBannerMode;
        private Windows.Devices.Sensors.Compass? _hardwareCompass;

        private readonly DispatcherTimer _tooltipTimer;
        private readonly DispatcherTimer _iconTimer;

        // ───────────────────────── Constructor ─────────────────────────
        public MainWindow()
        {
            InitializeComponent();

            _settings = AppSettings.Load();
            ThemeService.ApplyTheme(_settings.ThemeMode);
            ThemeService.OnThemeChanged += OnThemeChanged;
            LocalizationService.ApplyLanguage(_settings.Language, this);

            // Force-create the tray icon immediately so it appears even when launched
            // quietly with --startup (before MainWindow.Show() is ever called).
            TrayIcon.ForceCreate(enablesEfficiencyMode: false);

            // Set up tooltip timer (ticking every 1s)
            _tooltipTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _tooltipTimer.Tick += (_, _) => UpdateTooltip();

            // Set up dynamic tray icon timer (ticking every 60s)
            _iconTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(60)
            };
            _iconTimer.Tick += (_, _) => UpdateTrayIcon();

            // Hook up engine events
            _prayerEngine.OnStateUpdated += OnEngineStateUpdated;
            _prayerEngine.OnPrayerTimeReached += OnPrayerTimeReached;
            _prayerEngine.OnPreReminderReached += OnPreReminderReached;

            // Hook up audio playback state change & toast action buttons
            _notificationService.OnPlaybackStateChanged += OnAudioPlaybackStateChanged;
            _notificationService.OnToastAction += OnToastActionActivated;

            // Attach global hotkey hook early (works even when started minimized in tray)
            _hotkeyService.Attach(this);
            _hotkeyService.OnHotkeyPressed += OnGlobalHotkeyPressed;
            InitializeGlobalHotkey();
        }

        protected override void OnClosed(EventArgs e)
        {
            ThemeService.OnThemeChanged -= OnThemeChanged;
            ThemeService.StopListening();
            StopCompassSensor();
            _hotkeyService.Dispose();
            base.OnClosed(e);
        }

        private void OnThemeChanged()
        {
            UpdateNavButtonsVisuals();
            UpdateAdhkarCategoryButtons();
            _qiblaTicksBuilt = false;
            BuildCompassTicks();
            if (_isQiblaMapMode) DrawQiblaMap();
            if (_qiblaHasValidCoords) ApplyCompassRotation(animate: false);
            UpdateUI();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            PositionNearTaskbar();

            // Wire up cascading country & city dropdown events
            cmbCountry.SelectionChanged += CmbCountry_SelectionChanged;
            cmbCountry.DropDownClosed += CmbCountry_DropDownClosed;
            cmbCity.DropDownOpened += CmbCity_DropDownOpened;

            SyncSettingsToUI();
            UpdateNavButtonsVisuals();
            InitializeCompassSensor();
        }

        // ───────────────────────── Initialization ─────────────────────────
        public async Task InitializeAsync()
        {
            try
            {
                _prayerEngine.SetPreReminderMinutes(_settings.PreReminderMinutes);
                _prayerEngine.SetPrayerOffsets(_settings.PrayerOffsets);

                // Keep Windows Startup registry entry synced with current executable path
                if (_settings.LaunchOnStartup)
                {
                    StartupService.SetStartupEnabled(true);
                }

                // Initialize world locations database
                await _locationDb.InitializeAsync();
                _allCountries = [.. _locationDb.GetCountries()];
                Dispatcher.Invoke(SyncSettingsToUI);

                // Fetch or load cached schedule for today
                DateTime now = DateTime.Now;
                _currentMonth = await _alAdhanService.GetOrFetchScheduleAsync(_settings, now.Year, now.Month);

                // Check if next month is needed for boundary
                MonthlySchedule? nextMonth = null;
                if (now.Day >= DateTime.DaysInMonth(now.Year, now.Month) - 3)
                {
                    DateTime nextMonthDate = now.AddMonths(1);
                    nextMonth = await _alAdhanService.GetOrFetchScheduleAsync(_settings, nextMonthDate.Year, nextMonthDate.Month);
                }

                if (_currentMonth != null)
                {
                    _prayerEngine.LoadSchedules(_currentMonth, nextMonth);
                    _prayerEngine.Start();
                }

                // Start periodic timers
                _tooltipTimer.Start();
                _iconTimer.Start();

                // Initial icon and UI update
                UpdateTrayIcon();
                UpdateUI();

                // Update online/cached/calculated indicator
                bool isCalculated = _currentMonth?.IsCalculatedFallback ?? false;
                UpdateSyncStatusBadge(_currentMonth != null && !isCalculated, isCalculated);

                // Silently check GitHub Releases for updates & travel location in the background
                _ = CheckForUpdatesSilentlyAsync();
                _ = CheckForTravelLocationAsync();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MainWindow] Initialization error: {ex.Message}");
            }
        }

        // ───────────────────────── Positioning & Flyout Animations ─────────────────────────
        public void ShowFlyout(bool resetToHome = true)
        {
            bool wasHidden = !_hasShownOnce || Visibility != Visibility.Visible;
            if (resetToHome && wasHidden && _currentTab != AppTab.Today)
            {
                SwitchToTab(AppTab.Today);
            }

            PositionNearTaskbar();

            if (!_hasShownOnce)
            {
                _hasShownOnce = true;
                Show();
            }
            else
            {
                Visibility = Visibility.Visible;
            }

            Activate();
            Focus();

            var opacityAnim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(180));
            var slideAnim = new DoubleAnimation(18.0, 0.0, TimeSpan.FromMilliseconds(180))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };

            MainContainer.BeginAnimation(OpacityProperty, opacityAnim);
            FlyoutTransform.BeginAnimation(TranslateTransform.YProperty, slideAnim);
        }

        public void HideFlyout()
        {
            StopCompassSensor();
            if (Visibility != Visibility.Visible) return;

            var opacityAnim = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(120));
            var slideAnim = new DoubleAnimation(0.0, 12.0, TimeSpan.FromMilliseconds(120))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
            };

            slideAnim.Completed += (_, _) => Visibility = Visibility.Collapsed;

            MainContainer.BeginAnimation(OpacityProperty, opacityAnim);
            FlyoutTransform.BeginAnimation(TranslateTransform.YProperty, slideAnim);
        }

        private void PositionNearTaskbar()
        {
            Rect workArea = SystemParameters.WorkArea;
            double left = workArea.Right - Width - 12;
            double top = workArea.Bottom - Height - 12;

            Left = Math.Max(workArea.Left, left);
            Top = Math.Max(workArea.Top, top);
        }

        private void Window_Deactivated(object sender, EventArgs e)
        {
            // Close flyout on blur unless pinned, in settings, or a file dialog is open
            if (!_isPinned && !_isFileDialogOpen && _currentTab == AppTab.Today)
            {
                HideFlyout();
            }
        }

        // ───────────────────────── Navigation Tabs ─────────────────────────
        private void NavToday_Click(object sender, RoutedEventArgs e) => SwitchToTab(AppTab.Today);
        private void NavQibla_Click(object sender, RoutedEventArgs e) => SwitchToTab(AppTab.Qibla);
        private void NavMonthly_Click(object sender, RoutedEventArgs e) => SwitchToTab(AppTab.Monthly);
        private void NavAdhkar_Click(object sender, RoutedEventArgs e) => SwitchToTab(AppTab.Adhkar);
        private void NavSettings_Click(object sender, RoutedEventArgs e) => SwitchToTab(AppTab.Settings);

        private void SwitchToTab(AppTab tab)
        {
            _currentTab = tab;

            DashboardPanel.Visibility = tab == AppTab.Today ? Visibility.Visible : Visibility.Collapsed;
            QiblaPanel.Visibility = tab == AppTab.Qibla ? Visibility.Visible : Visibility.Collapsed;
            MonthlyPanel.Visibility = tab == AppTab.Monthly ? Visibility.Visible : Visibility.Collapsed;
            AdhkarPanel.Visibility = tab == AppTab.Adhkar ? Visibility.Visible : Visibility.Collapsed;
            SettingsPanel.Visibility = tab == AppTab.Settings ? Visibility.Visible : Visibility.Collapsed;

            UpdateNavButtonsVisuals();

            if (tab == AppTab.Today)
            {
                StopCompassSensor();
                UpdateUI();
            }
            else if (tab == AppTab.Qibla)
            {
                StartCompassSensorIfNeeded();
                UpdateQiblaUI();
            }
            else if (tab == AppTab.Monthly)
            {
                StopCompassSensor();
                UpdateMonthlyTimetableUI();
            }
            else if (tab == AppTab.Adhkar)
            {
                StopCompassSensor();
                UpdateAdhkarUI();
            }
            else if (tab == AppTab.Settings)
            {
                StopCompassSensor();
                SyncSettingsToUI();
            }
        }

        private void UpdateNavButtonsVisuals()
        {
            SetNavButtonStyle(navBtnToday, _currentTab == AppTab.Today);
            SetNavButtonStyle(navBtnQibla, _currentTab == AppTab.Qibla);
            SetNavButtonStyle(navBtnMonthly, _currentTab == AppTab.Monthly);
            SetNavButtonStyle(navBtnAdhkar, _currentTab == AppTab.Adhkar);
            SetNavButtonStyle(navBtnSettings, _currentTab == AppTab.Settings);
        }

        private void UpdateAdhkarUI()
        {
            icAdhkar.ItemsSource = AdhkarService.GetEntries(_currentAdhkarCategory, _settings.Language);
            UpdateAdhkarCategoryButtons();
            scrollAdhkar.ScrollToHome();
        }

        private void UpdateAdhkarCategoryButtons()
        {
            SetNavButtonStyle(btnAdhkarMorning, _currentAdhkarCategory == AdhkarCategory.Morning);
            SetNavButtonStyle(btnAdhkarAfterSalah, _currentAdhkarCategory == AdhkarCategory.AfterSalah);
            SetNavButtonStyle(btnAdhkarSleep, _currentAdhkarCategory == AdhkarCategory.BeforeSleep);
        }

        private void BtnAdhkarCategory_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string tag &&
                Enum.TryParse<AdhkarCategory>(tag, out var category))
            {
                _currentAdhkarCategory = category;
                UpdateAdhkarUI();
            }
        }

        private void BtnCopyDhikr_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (sender is Button btn && btn.Tag is string text && !string.IsNullOrEmpty(text))
                {
                    Clipboard.SetText(text);
                    txtAdhkarCopyFeedback.Visibility = Visibility.Visible;
                    var hideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
                    hideTimer.Tick += (_, _) =>
                    {
                        hideTimer.Stop();
                        txtAdhkarCopyFeedback.Visibility = Visibility.Collapsed;
                    };
                    hideTimer.Start();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MainWindow] Copy dhikr failed: {ex.Message}");
            }
        }

        private static void SetNavButtonStyle(Button btn, bool isActive)
        {
            if (isActive)
            {
                btn.Background = ThemeService.GetBrush("NavActiveBgBrush", "#0F2830");
                btn.Foreground = ThemeService.GetBrush("AccentCyanBrush", "#00D2B4");
            }
            else
            {
                btn.Background = Brushes.Transparent;
                btn.Foreground = ThemeService.GetBrush("SecondaryTextBrush", "#94A3B8");
            }
        }

        // ───────────────────────── UI Updates ─────────────────────────
        private void OnEngineStateUpdated()
        {
            Dispatcher.Invoke(UpdateUI);
        }

        private void UpdateUI()
        {
            var today = _prayerEngine.TodaySchedule;
            if (today != null)
            {
                txtLocation.Text = $"{_settings.City}, {_settings.Country}";
                txtTimezoneBadge.Text = string.IsNullOrEmpty(today.Timezone) ? "Detected Timezone" : today.Timezone;

                string gregDate = today.Date.ToString("ddd, d MMM yyyy", CultureInfo.InvariantCulture);
                string hijriDate = !string.IsNullOrEmpty(today.Hijri.FormattedDate)
                    ? today.Hijri.FormattedDate
                    : $"{today.Hijri.Day} {today.Hijri.Month} {today.Hijri.Year}";
                txtDualDate.Text = $"{gregDate} • {hijriDate} {today.Hijri.Designation}".Trim();

                // Next prayer hero countdown
                if (_prayerEngine.NextPrayerType.HasValue && _prayerEngine.NextPrayerDateTime.HasValue)
                {
                    txtHeroPrayerName.Text = LocalizationService.GetPrayerName(_prayerEngine.NextPrayerType.Value);
                    txtHeroPrayerTime.Text = FormatTime(TimeOnly.FromDateTime(_prayerEngine.NextPrayerDateTime.Value));

                    TimeSpan remaining = _prayerEngine.TimeUntilNext ?? TimeSpan.Zero;
                    txtCountdown.Text = remaining.ToString(@"hh\:mm\:ss");

                    const double cardInnerWidth = 328.0;
                    pbProgressFill.Width = Math.Clamp(_prayerEngine.ProgressPercentage * cardInnerWidth, 0.0, cardInnerWidth);
                }
                else
                {
                    txtHeroPrayerName.Text = "--";
                    txtHeroPrayerTime.Text = "--:--";
                    txtCountdown.Text = "--:--:--";
                    pbProgressFill.Width = 0;
                }

                // 6 Timetable Rows
                UpdatePrayerRow(PrayerType.Fajr, RowFajr, TimeFajr, TagFajr, BellIconFajr, today);
                UpdatePrayerRow(PrayerType.Sunrise, RowSunrise, TimeSunrise, TagSunrise, BellIconSunrise, today);
                UpdatePrayerRow(PrayerType.Dhuhr, RowDhuhr, TimeDhuhr, TagDhuhr, BellIconDhuhr, today);
                UpdatePrayerRow(PrayerType.Asr, RowAsr, TimeAsr, TagAsr, BellIconAsr, today);
                UpdatePrayerRow(PrayerType.Maghrib, RowMaghrib, TimeMaghrib, TagMaghrib, BellIconMaghrib, today);
                UpdatePrayerRow(PrayerType.Isha, RowIsha, TimeIsha, TagIsha, BellIconIsha, today);

                // Verse of the day card
                if (_settings.ShowDailyVerse)
                {
                    cardDailyVerse.Visibility = Visibility.Visible;
                    var verse = DailyVerseService.GetTodayVerse();
                    txtVerseArabic.Text = verse.ArabicText;
                    txtVerseEnglish.Text = $"\"{verse.EnglishText}\"";
                    txtVerseRef.Text = verse.Reference;
                    txtVerseTheme.Text = verse.Theme.ToUpperInvariant();
                }
                else
                {
                    cardDailyVerse.Visibility = Visibility.Collapsed;
                }
            }

            UpdateMuteUI();
        }

        private string FormatTime(TimeOnly time)
        {
            return _settings.Use12HourFormat ? time.ToString("hh:mm tt") : time.ToString("HH:mm");
        }

        private void UpdatePrayerRow(PrayerType type, Border rowBorder, TextBlock timeText, Border tagBorder, System.Windows.Shapes.Path bellIcon, DailySchedule today)
        {
            var prayer = today.GetPrayer(type);
            if (prayer != null)
            {
                TimeOnly t = prayer.Time;
                if (_settings.PrayerOffsets.TryGetValue(type, out int offset) && offset != 0)
                {
                    t = t.AddMinutes(offset);
                }
                timeText.Text = FormatTime(t);
            }

            bool isNext = _prayerEngine.NextPrayerType == type;
            DateTime now = DateTime.Now;
            bool isPassed = false;

            if (prayer != null)
            {
                DateTime prayerDt = today.Date.Date + prayer.Time.ToTimeSpan();
                if (_settings.PrayerOffsets.TryGetValue(type, out int offset) && offset != 0)
                {
                    prayerDt = prayerDt.AddMinutes(offset);
                }
                isPassed = now > prayerDt && !isNext;
            }

            rowBorder.Tag = isNext ? "Next" : null;
            rowBorder.Opacity = isPassed ? 0.45 : 1.0;
            tagBorder.Visibility = isNext ? Visibility.Visible : Visibility.Collapsed;

            bool alertEnabled = _settings.PrayerAlerts.TryGetValue(type, out bool en) && en;
            bellIcon.Fill = alertEnabled
                ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00D2B4"))
                : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#475569"));
        }

        // ───────────────────────── Qibla Compass Logic ─────────────────────────
        private void InitializeCompassSensor()
        {
            try
            {
                _hardwareCompass = Windows.Devices.Sensors.Compass.GetDefault();
                if (_hardwareCompass != null)
                {
                    uint minInterval = _hardwareCompass.MinimumReportInterval;
                    _hardwareCompass.ReportInterval = Math.Max(minInterval, 100u);
                }
            }
            catch (Exception ex)
            {
                _hardwareCompass = null;
                Debug.WriteLine($"[MainWindow] Compass sensor init: {ex.Message}");
            }

            UpdateQiblaSensorBadge(hasTrueNorth: false);
            BuildCompassTicks();
        }

        private void StartCompassSensorIfNeeded()
        {
            if (_hardwareCompass == null || _isCompassSubscribed || _currentTab != AppTab.Qibla || Visibility != Visibility.Visible)
            {
                return;
            }

            try
            {
                _smoothedHeadingSin = null;
                _smoothedHeadingCos = null;
                _hardwareCompass.ReadingChanged += HardwareCompass_ReadingChanged;
                _isCompassSubscribed = true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MainWindow] Compass subscribe failed: {ex.Message}");
            }
        }

        private void StopCompassSensor()
        {
            if (_hardwareCompass == null || !_isCompassSubscribed)
            {
                return;
            }

            try
            {
                _hardwareCompass.ReadingChanged -= HardwareCompass_ReadingChanged;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MainWindow] Compass unsubscribe failed: {ex.Message}");
            }
            finally
            {
                _isCompassSubscribed = false;
            }
        }

        private void HardwareCompass_ReadingChanged(Windows.Devices.Sensors.Compass sender, Windows.Devices.Sensors.CompassReadingChangedEventArgs args)
        {
            var reading = args.Reading;
            bool hasTrueNorth = reading.HeadingTrueNorth.HasValue;
            double? rawHeading = reading.HeadingTrueNorth ?? reading.HeadingMagneticNorth;
            if (!rawHeading.HasValue || !double.IsFinite(rawHeading.Value))
            {
                return;
            }

            // Circular exponential moving average so 359° <-> 0° transitions smoothly without jitter
            const double alpha = 0.25;
            double rad = rawHeading.Value * Math.PI / 180.0;
            double sinVal = Math.Sin(rad);
            double cosVal = Math.Cos(rad);

            if (_smoothedHeadingSin.HasValue && _smoothedHeadingCos.HasValue)
            {
                _smoothedHeadingSin = alpha * sinVal + (1.0 - alpha) * _smoothedHeadingSin.Value;
                _smoothedHeadingCos = alpha * cosVal + (1.0 - alpha) * _smoothedHeadingCos.Value;
            }
            else
            {
                _smoothedHeadingSin = sinVal;
                _smoothedHeadingCos = cosVal;
            }

            double smoothedDeg = QiblaService.NormalizeAngle(
                Math.Atan2(_smoothedHeadingSin.Value, _smoothedHeadingCos.Value) * 180.0 / Math.PI);
            var accuracy = reading.HeadingAccuracy;

            Dispatcher.BeginInvoke(() =>
            {
                if (!_isCompassSubscribed) return;

                _isUpdatingHeadingFromSensor = true;
                try
                {
                    _currentHeading = smoothedDeg;
                    sliderHeading.Value = Math.Round(smoothedDeg, 0) % 360.0;
                    txtCurrentHeading.Text = $"{smoothedDeg:0}° ({GetHeadingCardinalText(smoothedDeg)})";
                    UpdateQiblaSensorBadge(hasTrueNorth, accuracy);
                    ApplyCompassRotation(animate: false);

                    if (accuracy is Windows.Devices.Sensors.MagnetometerAccuracy.Unreliable or Windows.Devices.Sensors.MagnetometerAccuracy.Unknown)
                    {
                        ShowQiblaBanner(LocalizationService.Get("Qibla_AccLow"), LocalizationService.Get("Qibla_CalibrateBtn"), "calibrate");
                    }
                    else if (_qiblaBannerMode == "calibrate")
                    {
                        HideQiblaBanner();
                    }
                }
                finally
                {
                    _isUpdatingHeadingFromSensor = false;
                }
            });
        }

        private void UpdateQiblaSensorBadge(bool hasTrueNorth, Windows.Devices.Sensors.MagnetometerAccuracy? accuracy = null)
        {
            if (_hardwareCompass != null && _isCompassSubscribed)
            {
                string modeLabel = LocalizationService.Get(hasTrueNorth ? "Qibla_SensorLiveTrue" : "Qibla_SensorLiveMag");
                string colorHex = accuracy switch
                {
                    Windows.Devices.Sensors.MagnetometerAccuracy.High => "#10B981",
                    Windows.Devices.Sensors.MagnetometerAccuracy.Approximate => "#00D2B4",
                    Windows.Devices.Sensors.MagnetometerAccuracy.Unreliable or Windows.Devices.Sensors.MagnetometerAccuracy.Unknown => "#F59E0B",
                    _ => "#00D2B4"
                };

                txtQiblaSensorBadge.Text = modeLabel;
                var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorHex));
                dotQiblaSensor.Fill = brush;
                txtQiblaSensorBadge.Foreground = brush;
            }
            else if (_hardwareCompass != null)
            {
                txtQiblaSensorBadge.Text = LocalizationService.Get("Qibla_SensorLiveTrue");
                dotQiblaSensor.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00D2B4"));
                txtQiblaSensorBadge.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#94A3B8"));
            }
            else
            {
                txtQiblaSensorBadge.Text = LocalizationService.Get("Qibla_SensorManual");
                dotQiblaSensor.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#64748B"));
                txtQiblaSensorBadge.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#94A3B8"));
            }
        }

        private void ShowQiblaBanner(string message, string actionLabel, string mode)
        {
            _qiblaBannerMode = mode;
            txtQiblaBannerMessage.Text = message;
            btnQiblaBannerAction.Content = actionLabel;
            btnQiblaBannerAction.Visibility = string.IsNullOrEmpty(actionLabel) ? Visibility.Collapsed : Visibility.Visible;
            bannerQiblaStatus.Visibility = Visibility.Visible;
        }

        private void HideQiblaBanner()
        {
            _qiblaBannerMode = null;
            bannerQiblaStatus.Visibility = Visibility.Collapsed;
        }

        private void BuildCompassTicks()
        {
            if (_qiblaTicksBuilt) return;
            _qiblaTicksBuilt = true;

            canvasCompassTicks.Children.Clear();
            const double cx = 103.0;
            const double cy = 103.0;
            const double outerR = 96.0;

            for (int deg = 0; deg < 360; deg += 5)
            {
                bool isCardinal = deg % 90 == 0;
                bool isMajor = deg % 30 == 0;
                bool isMedium = deg % 15 == 0;

                double length = isCardinal ? 10.0 : isMajor ? 8.0 : isMedium ? 5.5 : 3.0;
                double innerR = outerR - length;
                double rad = (deg - 90.0) * Math.PI / 180.0;

                var line = new System.Windows.Shapes.Line
                {
                    X1 = cx + innerR * Math.Cos(rad),
                    Y1 = cy + innerR * Math.Sin(rad),
                    X2 = cx + outerR * Math.Cos(rad),
                    Y2 = cy + outerR * Math.Sin(rad),
                    StrokeThickness = isCardinal ? 1.8 : isMajor ? 1.2 : 0.8,
                    Stroke = new SolidColorBrush((Color)ColorConverter.ConvertFromString(
                        deg == 0 ? "#00D2B4" : isCardinal ? "#94A3B8" : isMajor ? "#475569" : "#283548"))
                };
                canvasCompassTicks.Children.Add(line);
            }
        }

        private (double Lat, double Lon)? ResolveQiblaCoordinates()
        {
            // Priority: exact schedule API coords -> saved user/detected coords -> known city table
            if (_currentMonth?.Latitude is double apiLat && _currentMonth?.Longitude is double apiLon &&
                QiblaService.IsValidCoordinate(apiLat, apiLon))
            {
                return (apiLat, apiLon);
            }

            if (_settings.Latitude is double setLat && _settings.Longitude is double setLon &&
                QiblaService.IsValidCoordinate(setLat, setLon))
            {
                return (setLat, setLon);
            }

            var known = QiblaService.GetKnownCoordinates(_settings.City);
            if (known.HasValue && QiblaService.IsValidCoordinate(known.Value.Lat, known.Value.Lng))
            {
                return (known.Value.Lat, known.Value.Lng);
            }

            return null;
        }

        private void UpdateQiblaUI()
        {
            BuildCompassTicks();
            txtQiblaCityLabel.Text = string.IsNullOrWhiteSpace(_settings.City) ? _settings.Country : _settings.City;
            UpdateQiblaSensorBadge(_hardwareCompass != null && _isCompassSubscribed);

            var coords = ResolveQiblaCoordinates();
            if (!coords.HasValue)
            {
                _qiblaHasValidCoords = false;
                _qiblaIsAtKaaba = false;
                _qiblaActiveLat = null;
                _qiblaActiveLon = null;

                txtQiblaDegrees.Text = "--.-°";
                txtQiblaCardinal.Text = "--";
                txtQiblaDistance.Text = "-- km";
                txtQiblaCoordinates.Text = "--";
                txtTurnGuidance.Text = LocalizationService.Get("Qibla_NoCoordsMsg");
                txtTurnGuidance.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F59E0B"));
                badgeQiblaAlignment.Visibility = Visibility.Collapsed;
                btnOpenQiblaMap.IsEnabled = false;
                ShowQiblaBanner(LocalizationService.Get("Qibla_NoCoordsMsg"), LocalizationService.Get("Qibla_ChangeCityBtn"), "settings");
                return;
            }

            double lat = coords.Value.Lat;
            double lon = coords.Value.Lon;
            _qiblaHasValidCoords = true;
            _qiblaActiveLat = lat;
            _qiblaActiveLon = lon;
            btnOpenQiblaMap.IsEnabled = true;

            if (_qiblaBannerMode is "settings" or "detectError")
            {
                HideQiblaBanner();
            }

            var qibla = QiblaService.Calculate(lat, lon);
            _calculatedQiblaBearing = qibla.BearingDegrees;
            _qiblaIsAtKaaba = qibla.IsAtKaaba;

            txtQiblaDegrees.Text = qibla.IsAtKaaba ? "--" : $"{qibla.BearingDegrees:0.0}°";
            txtQiblaCardinal.Text = qibla.IsAtKaaba ? "●" : qibla.CardinalDirection;
            txtQiblaDistance.Text = qibla.DistanceKm < 10
                ? $"{qibla.DistanceKm:0.0} km"
                : $"{qibla.DistanceKm:N0} km";
            txtQiblaCoordinates.Text = qibla.FormattedCoordinates;

            ApplyCompassRotation(animate: true);

            if (_isQiblaMapMode)
            {
                DrawQiblaMap();
            }
        }

        private void ApplyCompassRotation(bool animate = true)
        {
            if (!_qiblaHasValidCoords)
            {
                pbQiblaAlignment.Width = 0;
                txtAlignmentPct.Text = "--";
                return;
            }

            if (_qiblaIsAtKaaba)
            {
                badgeQiblaAlignment.Visibility = Visibility.Visible;
                txtAlignedBadgeLabel.Text = LocalizationService.Get("Qibla_AtKaaba");
                txtTurnGuidance.Text = LocalizationService.Get("Qibla_AtKaaba");
                txtTurnGuidance.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10B981"));
                pbQiblaAlignment.Width = 356.0;
                txtAlignmentPct.Text = "100%";
                ellipseAlignmentGlow.Opacity = 0.85;
                ellipseAlignmentGlow.Stroke = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10B981"));
                return;
            }

            double relativeAngle = QiblaService.NormalizeAngle(_calculatedQiblaBearing - _currentHeading);
            double signedDelta = QiblaService.ShortestSignedAngleDelta(_currentHeading, _calculatedQiblaBearing);
            double absDiff = Math.Abs(signedDelta);

            bool isExact = absDiff <= 2.0;
            bool isAligned = absDiff <= 6.0;

            double proximity = Math.Clamp(1.0 - (absDiff / 180.0), 0.0, 1.0);
            pbQiblaAlignment.Width = proximity * 356.0;
            txtAlignmentPct.Text = $"{Math.Round(proximity * 100):0}% • ±{absDiff:0}°";

            var emeraldBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10B981"));
            var tealBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00D2B4"));

            if (isAligned)
            {
                badgeQiblaAlignment.Visibility = Visibility.Visible;
                txtAlignedBadgeLabel.Text = LocalizationService.Get(isExact ? "Qibla_AlignedExact" : "Qibla_AlignedBanner");
                txtTurnGuidance.Text = LocalizationService.Get(isExact ? "Qibla_AlignedExact" : "Qibla_AlignedMsg");
                txtTurnGuidance.Foreground = emeraldBrush;
                ellipseAlignmentGlow.Stroke = emeraldBrush;
                ellipseAlignmentGlow.Opacity = isExact ? 0.9 : 0.6;
                hubKaabaBorder.BorderBrush = emeraldBrush;
                needleLeftFacet.Fill = emeraldBrush;
                pbQiblaAlignment.Background = emeraldBrush;
            }
            else
            {
                badgeQiblaAlignment.Visibility = Visibility.Collapsed;
                txtTurnGuidance.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#CBD5E1"));
                txtTurnGuidance.Text = signedDelta >= 0
                    ? LocalizationService.Format("Qibla_TurnRight", $"{absDiff:0}")
                    : LocalizationService.Format("Qibla_TurnLeft", $"{absDiff:0}");
                ellipseAlignmentGlow.Stroke = tealBrush;
                ellipseAlignmentGlow.Opacity = 0.12 + (proximity * 0.25);
                hubKaabaBorder.BorderBrush = tealBrush;
                needleLeftFacet.Fill = tealBrush;
                pbQiblaAlignment.Background = tealBrush;
            }

            // Shortest-path unwrapped rotation so crossing 359° <-> 1° never spins 358° backwards
            double step = QiblaService.ShortestSignedAngleDelta(_displayedNeedleAngle, relativeAngle);
            _displayedNeedleAngle += step;

            if (animate)
            {
                var anim = new DoubleAnimation(qiblaNeedleRotation.Angle, _displayedNeedleAngle, TimeSpan.FromMilliseconds(320))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                qiblaNeedleRotation.BeginAnimation(RotateTransform.AngleProperty, anim);
            }
            else
            {
                qiblaNeedleRotation.BeginAnimation(RotateTransform.AngleProperty, null);
                qiblaNeedleRotation.Angle = _displayedNeedleAngle;
            }
        }

        private void DrawQiblaMap()
        {
            canvasQiblaMap.Children.Clear();
            const double w = 332.0;
            const double h = 180.0;

            static double LonToX(double lon) => ((lon + 180.0) / 360.0) * w;
            static double LatToY(double lat) => ((90.0 - lat) / 180.0) * h;

            // Equirectangular graticule (every 30°)
            var gridBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#182235"));
            var axisBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#26354D"));

            for (int lon = -150; lon <= 150; lon += 30)
            {
                double x = LonToX(lon);
                canvasQiblaMap.Children.Add(new System.Windows.Shapes.Line
                {
                    X1 = x, Y1 = 0, X2 = x, Y2 = h,
                    Stroke = lon == 0 ? axisBrush : gridBrush,
                    StrokeThickness = lon == 0 ? 1.0 : 0.7
                });
            }

            for (int lat = -60; lat <= 60; lat += 30)
            {
                double y = LatToY(lat);
                canvasQiblaMap.Children.Add(new System.Windows.Shapes.Line
                {
                    X1 = 0, Y1 = y, X2 = w, Y2 = y,
                    Stroke = lat == 0 ? axisBrush : gridBrush,
                    StrokeThickness = lat == 0 ? 1.0 : 0.7
                });
            }

            if (!_qiblaHasValidCoords || !_qiblaActiveLat.HasValue || !_qiblaActiveLon.HasValue)
            {
                txtQiblaMapCaption.Text = LocalizationService.Get("Qibla_NoCoordsMsg");
                return;
            }

            double userLat = _qiblaActiveLat.Value;
            double userLon = _qiblaActiveLon.Value;
            var path = QiblaService.ComputeGreatCirclePath(userLat, userLon, 64);

            // Split polyline cleanly at the antimeridian (±180°)
            var segments = new List<PointCollection>();
            PointCollection? current = null;
            double? prevLon = null;

            foreach (var pt in path)
            {
                if (current == null || (prevLon.HasValue && Math.Abs(pt.Longitude - prevLon.Value) > 180.0))
                {
                    current = [];
                    segments.Add(current);
                }
                current.Add(new Point(LonToX(pt.Longitude), LatToY(pt.Latitude)));
                prevLon = pt.Longitude;
            }

            var routeBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00D2B4"));
            foreach (var seg in segments)
            {
                if (seg.Count < 2) continue;
                canvasQiblaMap.Children.Add(new System.Windows.Shapes.Polyline
                {
                    Points = seg,
                    Stroke = routeBrush,
                    StrokeThickness = 1.8,
                    StrokeDashArray = [3, 2]
                });
            }

            // Plot User marker (teal)
            double ux = LonToX(userLon);
            double uy = LatToY(userLat);
            var userHalo = new System.Windows.Shapes.Ellipse { Width = 14, Height = 14, Fill = new SolidColorBrush(Color.FromArgb(60, 0, 210, 180)) };
            Canvas.SetLeft(userHalo, ux - 7); Canvas.SetTop(userHalo, uy - 7);
            canvasQiblaMap.Children.Add(userHalo);

            var userDot = new System.Windows.Shapes.Ellipse { Width = 6, Height = 6, Fill = routeBrush };
            Canvas.SetLeft(userDot, ux - 3); Canvas.SetTop(userDot, uy - 3);
            canvasQiblaMap.Children.Add(userDot);

            // Plot Kaaba marker (amber)
            double kx = LonToX(QiblaService.KaabaLongitude);
            double ky = LatToY(QiblaService.KaabaLatitude);
            var kaabaBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F59E0B"));
            var kaabaHalo = new System.Windows.Shapes.Ellipse { Width = 14, Height = 14, Fill = new SolidColorBrush(Color.FromArgb(65, 245, 158, 11)) };
            Canvas.SetLeft(kaabaHalo, kx - 7); Canvas.SetTop(kaabaHalo, ky - 7);
            canvasQiblaMap.Children.Add(kaabaHalo);

            var kaabaDot = new System.Windows.Shapes.Ellipse { Width = 6, Height = 6, Fill = kaabaBrush };
            Canvas.SetLeft(kaabaDot, kx - 3); Canvas.SetTop(kaabaDot, ky - 3);
            canvasQiblaMap.Children.Add(kaabaDot);

            // Labels (clamped inside canvas bounds)
            var userLabel = new TextBlock { Text = _settings.City, FontSize = 9, FontWeight = FontWeights.SemiBold, Foreground = routeBrush };
            Canvas.SetLeft(userLabel, Math.Clamp(ux - 24, 4, w - 70));
            Canvas.SetTop(userLabel, uy < 18 ? uy + 8 : uy - 16);
            canvasQiblaMap.Children.Add(userLabel);

            var kaabaLabel = new TextBlock { Text = "Makkah", FontSize = 9, FontWeight = FontWeights.SemiBold, Foreground = kaabaBrush };
            Canvas.SetLeft(kaabaLabel, Math.Clamp(kx - 18, 4, w - 50));
            Canvas.SetTop(kaabaLabel, ky > h - 20 ? ky - 16 : ky + 8);
            canvasQiblaMap.Children.Add(kaabaLabel);

            txtQiblaMapCaption.Text = $"{QiblaService.FormatCoordinates(userLat, userLon)} → {QiblaService.FormatCoordinates(QiblaService.KaabaLatitude, QiblaService.KaabaLongitude)}";
        }

        private void BtnQiblaModeCompass_Click(object sender, RoutedEventArgs e)
        {
            _isQiblaMapMode = false;
            panelQiblaCompassView.Visibility = Visibility.Visible;
            panelQiblaMapView.Visibility = Visibility.Collapsed;
            btnQiblaModeCompass.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0F2830"));
            btnQiblaModeCompass.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00D2B4"));
            btnQiblaModeMap.Background = Brushes.Transparent;
            btnQiblaModeMap.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#94A3B8"));
        }

        private void BtnQiblaModeMap_Click(object sender, RoutedEventArgs e)
        {
            _isQiblaMapMode = true;
            panelQiblaCompassView.Visibility = Visibility.Collapsed;
            panelQiblaMapView.Visibility = Visibility.Visible;
            btnQiblaModeMap.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0F2830"));
            btnQiblaModeMap.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00D2B4"));
            btnQiblaModeCompass.Background = Brushes.Transparent;
            btnQiblaModeCompass.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#94A3B8"));
            DrawQiblaMap();
        }

        private void BtnOpenQiblaMap_Click(object sender, RoutedEventArgs e)
        {
            if (!_qiblaActiveLat.HasValue || !_qiblaActiveLon.HasValue) return;
            try
            {
                string lat = _qiblaActiveLat.Value.ToString("0.00000", System.Globalization.CultureInfo.InvariantCulture);
                string lon = _qiblaActiveLon.Value.ToString("0.00000", System.Globalization.CultureInfo.InvariantCulture);
                string url = $"https://www.openstreetmap.org/?mlat={lat}&mlon={lon}#map=16/{lat}/{lon}";
                Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MainWindow] Could not open map URL: {ex.Message}");
            }
        }

        private async void BtnQiblaDetect_Click(object sender, RoutedEventArgs e)
        {
            btnQiblaDetect.IsEnabled = false;
            ShowQiblaBanner(LocalizationService.Get("Qibla_Detecting"), string.Empty, "detecting");
            try
            {
                var detected = await _locationDb.AutoDetectLocationAsync();
                if (detected.HasValue)
                {
                    _settings.Country = detected.Value.Country;
                    _settings.City = detected.Value.City;
                    _settings.Latitude = null;
                    _settings.Longitude = null;
                    _settings.Save();

                    DateTime now = DateTime.Now;
                    _currentMonth = await _alAdhanService.GetOrFetchScheduleAsync(_settings, now.Year, now.Month);
                    if (_currentMonth?.Latitude is double lat && _currentMonth?.Longitude is double lon)
                    {
                        _settings.Latitude = lat;
                        _settings.Longitude = lon;
                        _settings.Save();
                    }

                    if (_currentMonth != null)
                    {
                        _prayerEngine.LoadSchedules(_currentMonth, null);
                    }

                    HideQiblaBanner();
                    UpdateQiblaUI();
                    UpdateUI();
                }
                else
                {
                    ShowQiblaBanner(LocalizationService.Get("Qibla_DetectFailed"), LocalizationService.Get("Qibla_ChangeCityBtn"), "detectError");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MainWindow] Qibla detect failed: {ex.Message}");
                ShowQiblaBanner(LocalizationService.Get("Qibla_DetectFailed"), LocalizationService.Get("Qibla_ChangeCityBtn"), "detectError");
            }
            finally
            {
                btnQiblaDetect.IsEnabled = true;
            }
        }

        private void BtnQiblaBannerAction_Click(object sender, RoutedEventArgs e)
        {
            if (_qiblaBannerMode == "calibrate")
            {
                panelQiblaCalibration.Visibility = Visibility.Visible;
            }
            else if (_qiblaBannerMode is "settings" or "detectError")
            {
                SwitchToTab(AppTab.Settings);
            }
        }

        private void BtnOpenCalibration_Click(object sender, RoutedEventArgs e)
        {
            panelQiblaCalibration.Visibility = panelQiblaCalibration.Visibility == Visibility.Visible
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        private void BtnCloseCalibration_Click(object sender, RoutedEventArgs e)
        {
            panelQiblaCalibration.Visibility = Visibility.Collapsed;
        }

        private void SliderHeading_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isUpdatingHeadingFromSensor) return;

            _currentHeading = e.NewValue;
            if (TxtCurrentHeading is { } txt)
            {
                txt.Text = $"{_currentHeading:0}° ({GetHeadingCardinalText(_currentHeading)})";
            }
            ApplyCompassRotation(animate: false);
        }

        private void BtnPresetHeading_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string tagStr && double.TryParse(tagStr, out double heading) && SliderHeading is { } slider)
            {
                slider.Value = heading;
            }
        }

        private void BtnPresetFaceQibla_Click(object sender, RoutedEventArgs e)
        {
            if (SliderHeading is { } slider && _qiblaHasValidCoords)
            {
                slider.Value = Math.Round(_calculatedQiblaBearing, 0) % 360.0;
            }
        }

        private static string GetHeadingCardinalText(double heading)
        {
            heading = ((heading % 360.0) + 360.0) % 360.0;
            if (heading >= 337.5 || heading < 22.5) return LocalizationService.Get("Qibla_FaceN");
            if (heading < 67.5) return LocalizationService.Get("Qibla_FaceNE");
            if (heading < 112.5) return LocalizationService.Get("Qibla_FaceE");
            if (heading < 157.5) return LocalizationService.Get("Qibla_FaceSE");
            if (heading < 202.5) return LocalizationService.Get("Qibla_FaceS");
            if (heading < 247.5) return LocalizationService.Get("Qibla_FaceSW");
            if (heading < 292.5) return LocalizationService.Get("Qibla_FaceW");
            return LocalizationService.Get("Qibla_FaceNW");
        }

        // ───────────────────────── Monthly Timetable Logic ─────────────────────────
        private void UpdateMonthlyTimetableUI()
        {
            if (_currentMonth == null || _currentMonth.Days == null) return;

            DateTime now = DateTime.Now;
            txtMonthlyTitle.Text = LocalizationService.Format("Monthly_TitleFmt", $"{now:MMMM yyyy}");

            var firstDay = _currentMonth.Days.FirstOrDefault();
            if (firstDay != null && !string.IsNullOrEmpty(firstDay.Hijri?.Month))
            {
                txtMonthlyHijri.Text = $"{firstDay.Hijri.Month} {firstDay.Hijri.Year} AH";
            }

            List<MonthlyDayRow> rows = [];
            foreach (var d in _currentMonth.Days)
            {
                var row = new MonthlyDayRow
                {
                    DayNumber = d.Date.Day,
                    DateString = d.Date.ToString("dd MMM ddd"),
                    HijriString = $"{d.Hijri?.Day} {d.Hijri?.Month}",
                    Fajr = FormatPrayerTime(d, PrayerType.Fajr),
                    Sunrise = FormatPrayerTime(d, PrayerType.Sunrise),
                    Dhuhr = FormatPrayerTime(d, PrayerType.Dhuhr),
                    Asr = FormatPrayerTime(d, PrayerType.Asr),
                    Maghrib = FormatPrayerTime(d, PrayerType.Maghrib),
                    Isha = FormatPrayerTime(d, PrayerType.Isha),
                    IsToday = d.Date.Date == now.Date
                };
                rows.Add(row);
            }

            icMonthlyDays.ItemsSource = rows;

            // Auto-scroll to Today's row centered in the viewport
            int todayIndex = rows.FindIndex(r => r.IsToday);
            if (todayIndex >= 0)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
                {
                    const double rowStep = 38.0; // MonthlyDayRowStyle: Height 35 + Margin 1.5 top/bottom
                    double targetOffset = Math.Max(0.0, (todayIndex * rowStep) - (scrollMonthlyDays.ViewportHeight / 2.0) + (rowStep / 2.0));
                    scrollMonthlyDays.ScrollToVerticalOffset(targetOffset);
                });
            }
        }

        private string FormatPrayerTime(DailySchedule day, PrayerType type)
        {
            var p = day.GetPrayer(type);
            if (p == null) return "--:--";
            TimeOnly t = p.Time;
            if (_settings.PrayerOffsets.TryGetValue(type, out int offset) && offset != 0)
            {
                t = t.AddMinutes(offset);
            }
            return FormatTime(t);
        }

        private void BtnCopyMonth_Click(object sender, RoutedEventArgs e)
        {
            if (_currentMonth == null || _currentMonth.Days == null) return;

            var sb = new StringBuilder();
            sb.AppendLine($"Waqt Monthly Prayer Timetable — {DateTime.Now:MMMM yyyy}");
            sb.AppendLine($"{_settings.City}, {_settings.Country}");
            sb.AppendLine(new string('-', 72));
            sb.AppendFormat("{0,-14} {1,-10} {2,-7} {3,-7} {4,-7} {5,-7} {6,-7}", "Date", "Fajr", "Sunrise", "Dhuhr", "Asr", "Maghrib", "Isha").AppendLine();
            sb.AppendLine(new string('-', 72));

            foreach (var d in _currentMonth.Days)
            {
                sb.AppendFormat("{0,-14} {1,-10} {2,-7} {3,-7} {4,-7} {5,-7} {6,-7}",
                    d.Date.ToString("dd MMM (ddd)"),
                    FormatPrayerTime(d, PrayerType.Fajr),
                    FormatPrayerTime(d, PrayerType.Sunrise),
                    FormatPrayerTime(d, PrayerType.Dhuhr),
                    FormatPrayerTime(d, PrayerType.Asr),
                    FormatPrayerTime(d, PrayerType.Maghrib),
                    FormatPrayerTime(d, PrayerType.Isha)).AppendLine();
            }

            Clipboard.SetText(sb.ToString());

            txtCopyFeedback.Visibility = Visibility.Visible;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
            timer.Tick += (_, _) =>
            {
                txtCopyFeedback.Visibility = Visibility.Collapsed;
                timer.Stop();
            };
            timer.Start();
        }

        private void MenuCopyTimetable_Click(object sender, RoutedEventArgs e)
        {
            var today = _prayerEngine.TodaySchedule;
            if (today == null) return;

            var sb = new StringBuilder();
            sb.AppendLine($"🕌 Waqt • Today's Prayer Timings ({today.Date:dd MMM yyyy})");
            sb.AppendLine($"📍 Location: {_settings.City}, {_settings.Country}");
            sb.AppendLine($"• Fajr:    {FormatPrayerTime(today, PrayerType.Fajr)}");
            sb.AppendLine($"• Sunrise: {FormatPrayerTime(today, PrayerType.Sunrise)}");
            sb.AppendLine($"• Dhuhr:   {FormatPrayerTime(today, PrayerType.Dhuhr)}");
            sb.AppendLine($"• Asr:     {FormatPrayerTime(today, PrayerType.Asr)}");
            sb.AppendLine($"• Maghrib: {FormatPrayerTime(today, PrayerType.Maghrib)}");
            sb.AppendLine($"• Isha:    {FormatPrayerTime(today, PrayerType.Isha)}");

            Clipboard.SetText(sb.ToString());
            System.Windows.MessageBox.Show("Today's prayer timetable has been copied to your clipboard!", "Waqt", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        // ───────────────────────── Audio Handlers ─────────────────────────
        private void OnAudioPlaybackStateChanged(bool isPlaying)
        {
            Dispatcher.Invoke(() =>
            {
                bannerAudioPlaying.Visibility = isPlaying ? Visibility.Visible : Visibility.Collapsed;
                if (!isPlaying && _settings.AutoResumeMediaAfterAthan)
                {
                    _ = _mediaAndCallService.ResumePausedMediaAsync();
                }
            });
        }

        private void BtnStopAudio_Click(object sender, RoutedEventArgs e)
        {
            _notificationService.StopAudio();
        }

        private void OnToastActionActivated(string action)
        {
            if (action == "stopAthan")
            {
                _notificationService.StopAudio();
            }
            else if (action == "muteAthan")
            {
                _notificationService.StopAudio();
                _settings.IsMuted = true;
                _settings.Save();
                UpdateMuteUI();
            }
        }

        private void BtnShuffleVerse_Click(object sender, RoutedEventArgs e)
        {
            var verse = DailyVerseService.GetNextVerse();
            txtVerseArabic.Text = verse.ArabicText;
            txtVerseEnglish.Text = $"\"{verse.EnglishText}\"";
            txtVerseRef.Text = verse.Reference;
            txtVerseTheme.Text = verse.Theme.ToUpperInvariant();
        }

        private void BtnCopyVerse_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var arabic = txtVerseArabic.Text;
                var english = txtVerseEnglish.Text;
                var reference = txtVerseRef.Text;

                var sb = new StringBuilder();
                sb.AppendLine(arabic);
                sb.AppendLine(english);
                sb.AppendLine($"— {reference}");

                Clipboard.SetText(sb.ToString().Trim());

                var feedback = TxtVerseCopyFeedback;
                if (feedback != null) feedback.Visibility = Visibility.Visible;
                var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
                timer.Tick += (_, _) =>
                {
                    if (feedback != null) feedback.Visibility = Visibility.Collapsed;
                    timer.Stop();
                };
                timer.Start();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MainWindow] Could not copy verse: {ex.Message}");
            }
        }

        private void UpdateTrayIcon()
        {
            try
            {
                int remainingMinutes = _prayerEngine.RemainingMinutes;
                var icon = TrayIconRenderer.RenderMinuteIcon(remainingMinutes);
                TrayIcon.Icon = icon;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MainWindow] Tray icon render error: {ex.Message}");
            }
        }

        private void UpdateTooltip()
        {
            try
            {
                if (_prayerEngine.NextPrayerType.HasValue && _prayerEngine.NextPrayerDateTime.HasValue)
                {
                    string prayer = LocalizationService.GetPrayerName(_prayerEngine.NextPrayerType.Value);
                    TimeSpan rem = _prayerEngine.TimeUntilNext ?? TimeSpan.Zero;
                    string remStr = rem.ToString(@"hh\:mm\:ss");
                    string timeStr = FormatTime(TimeOnly.FromDateTime(_prayerEngine.NextPrayerDateTime.Value));

                    TrayIcon.ToolTipText = $"Waqt • {prayer} ({remStr} | {timeStr}) • {_settings.City}";
                    trayMenuNextPrayer.Header = $"🕌 {LocalizationService.Get("Tray_NextPrefix")}: {prayer} ({remStr} • {timeStr})";
                }
                else
                {
                    TrayIcon.ToolTipText = $"Waqt • {_settings.City}, {_settings.Country}";
                    trayMenuNextPrayer.Header = $"🕌 Waqt • {_settings.City}";
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MainWindow] Tooltip update: {ex.Message}");
            }
        }

        private void UpdateMuteUI()
        {
            bool muted = _settings.IsMuted;
            iconMasterMute.Fill = muted
                ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#EF4444"))
                : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00D2B4"));

            menuMuteToggle.Header = LocalizationService.Get(muted ? "Tray_Unmute" : "Tray_Mute");
            sliderVolume.Value = _settings.Volume;
        }

        private void UpdateSyncStatusBadge(bool isOnline, bool isCalculated = false)
        {
            if (isCalculated)
            {
                dotSyncStatus.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F59E0B"));
                txtSyncStatus.Text = LocalizationService.Get("Dash_Calculated");
                return;
            }

            dotSyncStatus.Fill = isOnline
                ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10B981"))
                : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F59E0B"));
            txtSyncStatus.Text = LocalizationService.Get(isOnline ? "Dash_Online" : "Dash_Cached");
        }

        // ───────────────────────── Audio & Notification Handlers ─────────────────────────
        private void OnPrayerTimeReached(PrayerType prayer)
        {
            Dispatcher.Invoke(async () =>
            {
                if (!_settings.PrayerAlerts.TryGetValue(prayer, out bool alertEnabled) || !alertEnabled)
                {
                    return;
                }

                string timeStr = DateTime.Now.ToString("HH:mm");
                bool inActiveCall = _settings.SilentDuringCalls && _mediaAndCallService.IsMicrophoneInUse();

                if (_settings.ToastNotificationsEnabled)
                {
                    string cityNote = inActiveCall ? $"{_settings.City} • Silent (call active)" : _settings.City;
                    bool toastSent = _notificationService.SendPrayerToast(prayer, timeStr, cityNote);
                    if (!toastSent)
                    {
                        TrayIcon.ShowNotification($"{prayer} Prayer Time", $"It's time for {prayer} ({timeStr}) in {cityNote}");
                    }
                }

                if (_settings.PlayAthanEnabled && !_settings.IsMuted && !inActiveCall)
                {
                    if (_settings.AutoPauseMediaOnAthan)
                    {
                        await _mediaAndCallService.PauseActiveMediaAsync();
                    }
                    string? audioPath = await _muezzinService.EnsureAthanAudioPathAsync(_settings, prayer);
                    _notificationService.PlayAthanAudio(audioPath, _settings.Volume);
                }

                UpdateTrayIcon();
            });
        }

        private void OnPreReminderReached(PrayerType prayer)
        {
            Dispatcher.Invoke(() =>
            {
                if (!_settings.PrayerAlerts.TryGetValue(prayer, out bool alertEnabled) || !alertEnabled) return;

                bool inActiveCall = _settings.SilentDuringCalls && _mediaAndCallService.IsMicrophoneInUse();

                if (_settings.ToastNotificationsEnabled)
                {
                    bool toastSent = _notificationService.SendPreReminderToast(prayer, _settings.PreReminderMinutes, _settings.City);
                    if (!toastSent)
                    {
                        TrayIcon.ShowNotification($"{prayer} Prayer Reminder", $"{prayer} in {_settings.PreReminderMinutes} minutes in {_settings.City}");
                    }
                }

                if (_settings.PlayAthanEnabled && !_settings.IsMuted && !inActiveCall)
                {
                    _notificationService.PlayPreReminderChime(_settings.Volume);
                }
            });
        }

        // ───────────────────────── Tray Icon & Menu Clicks ─────────────────────────
        private void TrayIcon_TrayLeftMouseDown(object sender, RoutedEventArgs e)
        {
            if (Visibility == Visibility.Visible)
            {
                HideFlyout();
            }
            else
            {
                ShowFlyout();
            }
        }

        private void MenuOpen_Click(object sender, RoutedEventArgs e) => ShowFlyout();
        private async void MenuRefresh_Click(object sender, RoutedEventArgs e) => await TriggerSyncAsync();

        private void MenuMuteToggle_Click(object sender, RoutedEventArgs e)
        {
            _settings.IsMuted = !_settings.IsMuted;
            _settings.Save();
            UpdateMuteUI();
        }

        private void MenuTestAlert_Click(object sender, RoutedEventArgs e) => TriggerTestAlert();
        private void MenuSettings_Click(object sender, RoutedEventArgs e)
        {
            ShowFlyout(resetToHome: false);
            SwitchToTab(AppTab.Settings);
        }

        private void MenuExit_Click(object sender, RoutedEventArgs e)
        {
            _notificationService.StopAudio();
            System.Windows.Application.Current.Shutdown();
        }

        // ───────────────────────── Controls & Clicks ─────────────────────────
        private void BtnClose_Click(object sender, RoutedEventArgs e) => HideFlyout();

        private void BtnPin_Click(object sender, RoutedEventArgs e)
        {
            _isPinned = !_isPinned;
            iconPin.Fill = _isPinned
                ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00D2B4"))
                : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#94A3B8"));
            btnPin.ToolTip = _isPinned ? "Unpin flyout (auto-hide)" : "Pin flyout (keep open)";
        }

        private void BtnSettings_Click(object sender, RoutedEventArgs e) => SwitchToTab(AppTab.Settings);
        private void BtnLocation_Click(object sender, RoutedEventArgs e) => SwitchToTab(AppTab.Settings);

        private void Bell_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string tagName && Enum.TryParse<PrayerType>(tagName, out var prayerType))
            {
                bool current = _settings.PrayerAlerts.TryGetValue(prayerType, out bool val) && val;
                _settings.PrayerAlerts[prayerType] = !current;
                _settings.Save();
                UpdateUI();
            }
        }

        private void BtnMasterMute_Click(object sender, RoutedEventArgs e)
        {
            _settings.IsMuted = !_settings.IsMuted;
            _settings.Save();
            UpdateMuteUI();
        }

        private void SliderVolume_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_settings != null)
            {
                _settings.Volume = e.NewValue;
                _settings.Save();
            }
        }

        private async void BtnSync_Click(object sender, RoutedEventArgs e) => await TriggerSyncAsync();

        private async Task TriggerSyncAsync()
        {
            if (_isSyncing) return;
            _isSyncing = true;

            var rotateAnim = new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(700))
            {
                RepeatBehavior = new RepeatBehavior(2)
            };
            syncRotation.BeginAnimation(RotateTransform.AngleProperty, rotateAnim);

            try
            {
                DateTime now = DateTime.Now;
                _currentMonth = await _alAdhanService.FetchMonthlyScheduleAsync(
                    _settings.City, _settings.Country, _settings.CalculationMethod, _settings.AsrJuristic, now.Year, now.Month);

                if (_currentMonth != null)
                {
                    _alAdhanService.SaveScheduleToCache(_currentMonth);
                    _prayerEngine.LoadSchedules(_currentMonth, null);
                    UpdateSyncStatusBadge(true);
                }
                else
                {
                    UpdateSyncStatusBadge(false);
                }

                UpdateTrayIcon();
                UpdateUI();

                if (_currentTab == AppTab.Qibla) UpdateQiblaUI();
                if (_currentTab == AppTab.Monthly) UpdateMonthlyTimetableUI();
            }
            finally
            {
                _isSyncing = false;
            }
        }

        // ───────────────────────── In-App Auto-Updater ─────────────────────────
        private async Task CheckForUpdatesSilentlyAsync()
        {
            await Task.Delay(TimeSpan.FromSeconds(4));
            UpdateCheckResult result = await _updateService.CheckForUpdatesAsync();
            if (result.IsUpdateAvailable)
            {
                Dispatcher.Invoke(() => ApplyUpdateCheckResult(result));
            }
        }

        private async void BtnCheckUpdates_Click(object sender, RoutedEventArgs e)
        {
            if (BtnCheckUpdates is { } checkBtn) checkBtn.IsEnabled = false;
            if (TxtUpdateStatus is { } statusTxt)
            {
                statusTxt.Text = "Checking GitHub Releases...";
                statusTxt.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#94A3B8"));
            }

            try
            {
                UpdateCheckResult result = await _updateService.CheckForUpdatesAsync();
                ApplyUpdateCheckResult(result);
            }
            finally
            {
                if (BtnCheckUpdates is { } checkBtn2) checkBtn2.IsEnabled = true;
            }
        }

        private void ApplyUpdateCheckResult(UpdateCheckResult result)
        {
            if (!string.IsNullOrEmpty(result.ErrorMessage))
            {
                if (BtnSettingsUpdateNow is { } hiddenBtn) hiddenBtn.Visibility = Visibility.Collapsed;
                if (TxtUpdateStatus is { } errTxt)
                {
                    errTxt.Text = result.ErrorMessage;
                    errTxt.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F59E0B"));
                }
                return;
            }

            if (result.IsUpdateAvailable)
            {
                _availableUpdate = result;
                if (TxtUpdateBannerText is { } bannerTxt)
                {
                    bannerTxt.Text = $"Update v{result.LatestVersion} available";
                }
                if (BannerUpdateAvailable is { } banner)
                {
                    banner.Visibility = Visibility.Visible;
                }
                if (BtnSettingsUpdateNow is { } settingsUpdateBtn)
                {
                    settingsUpdateBtn.Visibility = Visibility.Visible;
                    settingsUpdateBtn.IsEnabled = true;
                }
                if (TxtUpdateStatus is { } statusTxt)
                {
                    statusTxt.Text = $"v{result.LatestVersion} available";
                    statusTxt.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10B981"));
                }
            }
            else
            {
                if (BtnSettingsUpdateNow is { } hiddenBtn) hiddenBtn.Visibility = Visibility.Collapsed;
                if (TxtUpdateStatus is { } statusTxt)
                {
                    statusTxt.Text = $"Up to date (v{result.CurrentVersion}) ✓";
                    statusTxt.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10B981"));
                }
            }
        }

        private async void BtnUpdateNow_Click(object sender, RoutedEventArgs e)
        {
            if (_isUpdating || _availableUpdate == null) return;

            if (!UpdateService.CanSelfUpdate() || string.IsNullOrWhiteSpace(_availableUpdate.DownloadUrl))
            {
                // Running via dotnet run / dev environment or no zip asset found: open release page
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = string.IsNullOrWhiteSpace(_availableUpdate.ReleaseUrl)
                            ? "https://github.com/zakariaho23/Waqt/releases"
                            : _availableUpdate.ReleaseUrl,
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[MainWindow] Could not open release URL: {ex.Message}");
                }
                return;
            }

            _isUpdating = true;
            if (BtnUpdateNow is { } updateBtn) updateBtn.IsEnabled = false;
            if (BtnSettingsUpdateNow is { } settingsBtn) settingsBtn.IsEnabled = false;

            try
            {
                var progress = new Progress<double>(pct =>
                {
                    string dlText = $"Downloading v{_availableUpdate.LatestVersion}... {pct:0}%";
                    if (TxtUpdateBannerText is { } bannerTxt) bannerTxt.Text = dlText;
                    if (TxtUpdateStatus is { } statusTxt) statusTxt.Text = dlText;
                });

                string startText = $"Downloading v{_availableUpdate.LatestVersion}...";
                if (TxtUpdateBannerText is { } startTxt) startTxt.Text = startText;
                if (TxtUpdateStatus is { } startStatusTxt) startStatusTxt.Text = startText;

                bool launched = await _updateService.DownloadAndApplyUpdateAsync(_availableUpdate, progress);
                if (launched)
                {
                    const string restartText = "Installing update & restarting...";
                    if (TxtUpdateBannerText is { } restartTxt) restartTxt.Text = restartText;
                    if (TxtUpdateStatus is { } restartStatusTxt) restartStatusTxt.Text = restartText;
                    _notificationService.StopAudio();
                    System.Windows.Application.Current.Shutdown();
                }
                else
                {
                    const string failText = "Update failed — try downloading from GitHub";
                    if (TxtUpdateBannerText is { } failTxt) failTxt.Text = failText;
                    if (TxtUpdateStatus is { } failStatusTxt) failStatusTxt.Text = failText;
                    if (BtnUpdateNow is { } btn) btn.IsEnabled = true;
                    if (BtnSettingsUpdateNow is { } sBtn) sBtn.IsEnabled = true;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MainWindow] Update error: {ex.Message}");
                const string errText = "Update download failed";
                if (TxtUpdateBannerText is { } errTxt) errTxt.Text = errText;
                if (TxtUpdateStatus is { } errStatusTxt) errStatusTxt.Text = errText;
                if (BtnUpdateNow is { } btn) btn.IsEnabled = true;
                if (BtnSettingsUpdateNow is { } sBtn) sBtn.IsEnabled = true;
            }
            finally
            {
                _isUpdating = false;
            }
        }

        private void BtnDismissUpdate_Click(object sender, RoutedEventArgs e)
        {
            if (BannerUpdateAvailable is { } banner)
            {
                banner.Visibility = Visibility.Collapsed;
            }
        }

        // ───────────────────────── Travel Auto-Detection ─────────────────────────
        private async Task CheckForTravelLocationAsync()
        {
            if (!_settings.TravelAutoDetectEnabled) return;

            await Task.Delay(TimeSpan.FromSeconds(6));
            (string Country, string City)? detected = await _locationDb.AutoDetectLocationAsync();
            if (!detected.HasValue) return;

            string normDetectedCity = NormalizeCityForCompare(detected.Value.City);
            string normCurrentCity = NormalizeCityForCompare(_settings.City);

            if (string.IsNullOrEmpty(normDetectedCity) ||
                normDetectedCity == normCurrentCity ||
                normDetectedCity == _dismissedTravelCity)
            {
                return;
            }

            _detectedTravelLocation = detected.Value;
            Dispatcher.Invoke(() =>
            {
                if (TxtTravelBannerText is { } txt)
                {
                    txt.Text = LocalizationService.Format("Dash_TravelPrompt", detected.Value.City, detected.Value.Country);
                }
                if (BannerTravelDetected is { } banner)
                {
                    banner.Visibility = Visibility.Visible;
                }
            });
        }

        private async void BtnApplyTravel_Click(object sender, RoutedEventArgs e)
        {
            if (_detectedTravelLocation is not { } target) return;

            if (BtnApplyTravel is { } btn) btn.IsEnabled = false;
            try
            {
                _settings.City = target.City;
                _settings.Country = target.Country;
                _settings.Latitude = null;
                _settings.Longitude = null;
                _settings.Save();

                await TriggerSyncAsync();
                UpdateQiblaUI();
                UpdateMonthlyTimetableUI();
                SyncSettingsToUI();

                if (BannerTravelDetected is { } banner)
                {
                    banner.Visibility = Visibility.Collapsed;
                }
            }
            finally
            {
                if (BtnApplyTravel is { } btn2) btn2.IsEnabled = true;
            }
        }

        private void BtnDismissTravel_Click(object sender, RoutedEventArgs e)
        {
            if (_detectedTravelLocation.HasValue)
            {
                _dismissedTravelCity = NormalizeCityForCompare(_detectedTravelLocation.Value.City);
            }
            if (BannerTravelDetected is { } banner)
            {
                banner.Visibility = Visibility.Collapsed;
            }
        }

        private static string NormalizeCityForCompare(string? city)
        {
            if (string.IsNullOrWhiteSpace(city)) return string.Empty;
            return city.Trim()
                .ToLowerInvariant()
                .Replace("ş", "s")
                .Replace("ı", "i")
                .Replace("ğ", "g")
                .Replace("ü", "u")
                .Replace("ö", "o")
                .Replace("ç", "c")
                .Replace("â", "a")
                .Replace("î", "i")
                .Replace("û", "u")
                .Replace("-", "")
                .Replace(" ", "");
        }

        // ───────────────────────── Global Hotkey ─────────────────────────
        private void InitializeGlobalHotkey()
        {
            _pendingModifiers = GlobalHotkeyService.ParseModifiers(_settings.HotkeyModifiers);
            _pendingKey = GlobalHotkeyService.ParseKey(_settings.HotkeyKey);

            if (!_settings.GlobalHotkeyEnabled)
            {
                UpdateHotkeyStatus("Global shortcut disabled", "#64748B");
                return;
            }

            (bool success, string? error) = _hotkeyService.Register(_pendingModifiers, _pendingKey);
            if (success)
            {
                UpdateHotkeyStatus($"✓ Active: {GlobalHotkeyService.FormatHotkey(_pendingModifiers, _pendingKey)}", "#10B981");
            }
            else
            {
                UpdateHotkeyStatus($"⚠ {error}", "#EF4444");
            }
        }

        private void OnGlobalHotkeyPressed()
        {
            if (Visibility == Visibility.Visible)
            {
                HideFlyout();
            }
            else
            {
                ShowFlyout();
            }
        }

        private void TxtHotkeyBox_GotFocus(object sender, RoutedEventArgs e)
        {
            if (TxtHotkeyBox is { } box)
            {
                box.Text = "Press key combination...";
            }
        }

        private void TxtHotkeyBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (TxtHotkeyBox is { } box)
            {
                box.Text = GlobalHotkeyService.FormatHotkey(_pendingModifiers, _pendingKey);
            }
        }

        private void TxtHotkeyBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            e.Handled = true;

            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (GlobalHotkeyService.IsModifierOnlyKey(key))
            {
                return;
            }

            ModifierKeys mods = Keyboard.Modifiers;

            if (key == Key.Escape && mods == ModifierKeys.None)
            {
                Keyboard.ClearFocus();
                return;
            }

            if (mods == ModifierKeys.None)
            {
                UpdateHotkeyStatus("⚠ Include Ctrl, Alt, or Shift (e.g. Alt + Shift + W).", "#F59E0B");
                return;
            }

            // Immediately test registration to detect if Windows or another app already took this shortcut
            (bool ok, string? err) = _hotkeyService.Register(mods, key);
            if (ok)
            {
                _pendingModifiers = mods;
                _pendingKey = key;
                if (TxtHotkeyBox is { } box)
                {
                    box.Text = GlobalHotkeyService.FormatHotkey(mods, key);
                }
                UpdateHotkeyStatus($"✓ Active: {GlobalHotkeyService.FormatHotkey(mods, key)}", "#10B981");
                Keyboard.ClearFocus();
            }
            else
            {
                if (TxtHotkeyBox is { } box)
                {
                    box.Text = GlobalHotkeyService.FormatHotkey(_pendingModifiers, _pendingKey);
                }
                UpdateHotkeyStatus($"⚠ {err}", "#EF4444");
            }
        }

        private void BtnResetHotkey_Click(object sender, RoutedEventArgs e)
        {
            const ModifierKeys defaultMods = ModifierKeys.Alt | ModifierKeys.Shift;
            const Key defaultKey = Key.W;

            (bool ok, string? err) = _hotkeyService.Register(defaultMods, defaultKey);
            if (ok)
            {
                _pendingModifiers = defaultMods;
                _pendingKey = defaultKey;
                if (TxtHotkeyBox is { } box)
                {
                    box.Text = GlobalHotkeyService.FormatHotkey(defaultMods, defaultKey);
                }
                UpdateHotkeyStatus($"✓ Active: {GlobalHotkeyService.FormatHotkey(defaultMods, defaultKey)}", "#10B981");
            }
            else
            {
                UpdateHotkeyStatus($"⚠ {err}", "#EF4444");
            }
        }

        private void UpdateHotkeyStatus(string message, string hexColor)
        {
            if (TxtHotkeyStatus is { } statusTxt)
            {
                statusTxt.Text = message;
                statusTxt.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hexColor));
            }
        }

        private void BtnAttribution_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "https://github.com/zakariaho23",
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[MainWindow] Could not launch browser: {ex.Message}");
            }
        }

        // ───────────────────────── Settings Logic ─────────────────────────
        private void SyncSettingsToUI()
        {
            _isFilteringLocation = true;
            try
            {
                _allCountries = [.. _locationDb.GetCountries()];
                cmbCountry.ItemsSource = _allCountries;

                var matchedCountry = _allCountries.FirstOrDefault(c => c.Equals(_settings.Country, StringComparison.OrdinalIgnoreCase));
                if (matchedCountry != null)
                {
                    cmbCountry.SelectedItem = matchedCountry;
                }
                else if (_allCountries.Count > 0)
                {
                    cmbCountry.SelectedItem = _allCountries[0];
                }

                string currentCountry = cmbCountry.SelectedItem as string ?? _settings.Country;
                _currentCountryCities = [.. _locationDb.GetCitiesForCountry(currentCountry)];

                if (!string.IsNullOrWhiteSpace(_settings.City) &&
                    !_currentCountryCities.Any(c => c.Equals(_settings.City, StringComparison.OrdinalIgnoreCase)))
                {
                    _currentCountryCities.Insert(0, _settings.City);
                }

                cmbCity.ItemsSource = _currentCountryCities;
                var matchedCity = _currentCountryCities.FirstOrDefault(c => c.Equals(_settings.City, StringComparison.OrdinalIgnoreCase));
                if (matchedCity != null)
                {
                    cmbCity.SelectedItem = matchedCity;
                }
                else if (_currentCountryCities.Count > 0)
                {
                    cmbCity.SelectedItem = _currentCountryCities[0];
                }
            }
            finally
            {
                _isFilteringLocation = false;
            }

            // Calculation method
            foreach (ComboBoxItem item in cmbMethod.Items)
            {
                if (int.TryParse(item.Tag?.ToString(), out int methodId) && methodId == _settings.CalculationMethod)
                {
                    cmbMethod.SelectedItem = item;
                    break;
                }
            }

            // Asr school
            foreach (ComboBoxItem item in cmbAsrSchool.Items)
            {
                if (int.TryParse(item.Tag?.ToString(), out int schoolId) && schoolId == _settings.AsrJuristic)
                {
                    cmbAsrSchool.SelectedItem = item;
                    break;
                }
            }

            // Display toggles & Language
            _isFilteringLocation = true;
            try
            {
                if (CmbLanguage is { } langCmb)
                {
                    foreach (ComboBoxItem item in langCmb.Items)
                    {
                        if (string.Equals(item.Tag?.ToString(), _settings.Language, StringComparison.OrdinalIgnoreCase))
                        {
                            langCmb.SelectedItem = item;
                            break;
                        }
                    }
                }
                if (CmbTheme is { } themeCmb)
                {
                    foreach (ComboBoxItem item in themeCmb.Items)
                    {
                        if (string.Equals(item.Tag?.ToString(), _settings.ThemeMode, StringComparison.OrdinalIgnoreCase))
                        {
                            themeCmb.SelectedItem = item;
                            break;
                        }
                    }
                }
            }
            finally
            {
                _isFilteringLocation = false;
            }
            chk12HourFormat.IsChecked = _settings.Use12HourFormat;
            chkShowDailyVerse.IsChecked = _settings.ShowDailyVerse;
            if (ChkTravelAutoDetect is { } travelChk) travelChk.IsChecked = _settings.TravelAutoDetectEnabled;

            // Notification toggles
            chkToastEnabled.IsChecked = _settings.ToastNotificationsEnabled;
            chkAthanEnabled.IsChecked = _settings.PlayAthanEnabled;
            if (ChkAutoPauseMedia is { } pauseChk) pauseChk.IsChecked = _settings.AutoPauseMediaOnAthan;
            if (ChkAutoResumeMedia is { } resumeChk) resumeChk.IsChecked = _settings.AutoResumeMediaAfterAthan;
            if (ChkSilentDuringCalls is { } callChk) callChk.IsChecked = _settings.SilentDuringCalls;

            // Pre-reminder
            foreach (ComboBoxItem item in cmbPreReminder.Items)
            {
                if (int.TryParse(item.Tag?.ToString(), out int mins) && mins == _settings.PreReminderMinutes)
                {
                    cmbPreReminder.SelectedItem = item;
                    break;
                }
            }

            // Muezzin & Fajr Athan
            string effectiveMuezzin = MuezzinService.ResolveEffectiveId(_settings);
            if (CmbMuezzin is { } muezzinCmb)
            {
                foreach (ComboBoxItem item in muezzinCmb.Items)
                {
                    if (string.Equals(item.Tag?.ToString(), effectiveMuezzin, StringComparison.OrdinalIgnoreCase))
                    {
                        muezzinCmb.SelectedItem = item;
                        break;
                    }
                }
            }
            if (ChkUseFajrAthan is { } fajrChk) fajrChk.IsChecked = _settings.UseFajrAthan;
            UpdateMuezzinStatusLabel(effectiveMuezzin);

            // Audio path
            txtAudioPath.Text = string.IsNullOrEmpty(_settings.CustomAthanFilePath)
                ? "Built-in Harmonic Chime"
                : Path.GetFileName(_settings.CustomAthanFilePath);

            // Minute calibration offsets
            SetSliderOffset(sliderOffsetFajr, txtOffsetFajr, PrayerType.Fajr);
            SetSliderOffset(sliderOffsetDhuhr, txtOffsetDhuhr, PrayerType.Dhuhr);
            SetSliderOffset(sliderOffsetAsr, txtOffsetAsr, PrayerType.Asr);
            SetSliderOffset(sliderOffsetMaghrib, txtOffsetMaghrib, PrayerType.Maghrib);
            SetSliderOffset(sliderOffsetIsha, txtOffsetIsha, PrayerType.Isha);

            // Startup, Hotkey & Version
            chkLaunchStartup.IsChecked = StartupService.IsStartupEnabled();
            if (ChkGlobalHotkey is { } hkChk) hkChk.IsChecked = _settings.GlobalHotkeyEnabled;
            _pendingModifiers = GlobalHotkeyService.ParseModifiers(_settings.HotkeyModifiers);
            _pendingKey = GlobalHotkeyService.ParseKey(_settings.HotkeyKey);
            if (TxtHotkeyBox is { } hkBox)
            {
                hkBox.Text = GlobalHotkeyService.FormatHotkey(_pendingModifiers, _pendingKey);
            }
            if (TxtAppVersion is { } verTxt)
            {
                verTxt.Text = $"Version {UpdateService.GetCurrentVersionString()}";
            }
        }

        private void SetSliderOffset(Slider slider, TextBlock text, PrayerType type)
        {
            int val = _settings.PrayerOffsets.TryGetValue(type, out int o) ? o : 0;
            slider.Value = val;
            text.Text = $"{val:+#;-#;0}m";
        }

        private void SliderOffset_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (sender == sliderOffsetFajr && txtOffsetFajr != null)
                txtOffsetFajr.Text = $"{(int)e.NewValue:+#;-#;0}m";
            else if (sender == sliderOffsetDhuhr && txtOffsetDhuhr != null)
                txtOffsetDhuhr.Text = $"{(int)e.NewValue:+#;-#;0}m";
            else if (sender == sliderOffsetAsr && txtOffsetAsr != null)
                txtOffsetAsr.Text = $"{(int)e.NewValue:+#;-#;0}m";
            else if (sender == sliderOffsetMaghrib && txtOffsetMaghrib != null)
                txtOffsetMaghrib.Text = $"{(int)e.NewValue:+#;-#;0}m";
            else if (sender == sliderOffsetIsha && txtOffsetIsha != null)
                txtOffsetIsha.Text = $"{(int)e.NewValue:+#;-#;0}m";
        }

        private void CmbCountry_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isFilteringLocation) return;
            string? country = cmbCountry.SelectedItem as string ?? cmbCountry.Text;
            UpdateCitiesForCountry(country, selectFirst: true);
        }

        private void CmbCountry_DropDownClosed(object? sender, EventArgs e)
        {
            if (_isFilteringLocation) return;
            string country = (cmbCountry.SelectedItem as string ?? cmbCountry.Text).Trim();
            UpdateCitiesForCountry(country, selectFirst: false);
        }

        private void CmbCity_DropDownOpened(object? sender, EventArgs e)
        {
            string country = (cmbCountry.SelectedItem as string ?? cmbCountry.Text).Trim();
            if (_currentCountryCities == null || _currentCountryCities.Count == 0)
            {
                UpdateCitiesForCountry(country, selectFirst: false);
            }
        }

        private void UpdateCitiesForCountry(string? country, bool selectFirst)
        {
            if (string.IsNullOrWhiteSpace(country)) return;

            var cities = _locationDb.GetCitiesForCountry(country).ToList();
            if (cities.Count > 0)
            {
                _currentCountryCities = cities;
                cmbCity.ItemsSource = _currentCountryCities;

                string currentCity = (cmbCity.SelectedItem as string ?? cmbCity.Text).Trim();
                var matched = cities.FirstOrDefault(c => c.Equals(currentCity, StringComparison.OrdinalIgnoreCase));
                if (matched != null)
                {
                    cmbCity.SelectedItem = matched;
                }
                else if (selectFirst)
                {
                    cmbCity.SelectedItem = cities[0];
                }
            }
        }

        private async void BtnAutoDetect_Click(object sender, RoutedEventArgs e)
        {
            btnAutoDetect.IsEnabled = false;
            try
            {
                var detected = await _locationDb.AutoDetectLocationAsync();
                if (detected.HasValue)
                {
                    _isFilteringLocation = true;
                    try
                    {
                        var matchedCountry = _allCountries.FirstOrDefault(c => c.Equals(detected.Value.Country, StringComparison.OrdinalIgnoreCase));
                        if (matchedCountry != null)
                        {
                            cmbCountry.SelectedItem = matchedCountry;
                        }
                        else
                        {
                            _allCountries.Insert(0, detected.Value.Country);
                            cmbCountry.ItemsSource = null;
                            cmbCountry.ItemsSource = _allCountries;
                            cmbCountry.SelectedItem = detected.Value.Country;
                        }

                        _currentCountryCities = [.. _locationDb.GetCitiesForCountry(detected.Value.Country)];
                        if (!_currentCountryCities.Any(c => c.Equals(detected.Value.City, StringComparison.OrdinalIgnoreCase)))
                        {
                            _currentCountryCities.Insert(0, detected.Value.City);
                        }
                        cmbCity.ItemsSource = _currentCountryCities;

                        var matchedCity = _currentCountryCities.FirstOrDefault(c => c.Equals(detected.Value.City, StringComparison.OrdinalIgnoreCase)) ?? detected.Value.City;
                        cmbCity.SelectedItem = matchedCity;
                    }
                    finally
                    {
                        _isFilteringLocation = false;
                    }

                    BtnVerifyLocation_Click(sender, e);
                }
                else
                {
                    System.Windows.MessageBox.Show("Could not auto-detect location. Please select your country and city manually.", "Waqt", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            finally
            {
                btnAutoDetect.IsEnabled = true;
            }
        }

        private async void BtnVerifyLocation_Click(object sender, RoutedEventArgs e)
        {
            string city = (cmbCity.SelectedItem as string ?? cmbCity.Text).Trim();
            string country = (cmbCountry.SelectedItem as string ?? cmbCountry.Text).Trim();

            if (string.IsNullOrEmpty(city) || string.IsNullOrEmpty(country))
            {
                System.Windows.MessageBox.Show("Please enter or select both City and Country.", "Waqt", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnVerifyLocation.IsEnabled = false;
            btnVerifyLocation.Content = "Verifying...";

            try
            {
                int method = GetSelectedMethodId();
                int school = GetSelectedSchoolId();
                DateTime now = DateTime.Now;

                var result = await _alAdhanService.FetchMonthlyScheduleAsync(city, country, method, school, now.Year, now.Month);
                if (result != null && !string.IsNullOrEmpty(result.Timezone))
                {
                    lblResolvedTimezone.Text = result.Timezone;
                    lblResolvedTimezone.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10B981"));
                }
                else
                {
                    lblResolvedTimezone.Text = "Not found / Offline";
                    lblResolvedTimezone.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#EF4444"));
                }
            }
            finally
            {
                btnVerifyLocation.IsEnabled = true;
                btnVerifyLocation.Content = "Fetch & Verify";
            }
        }

        private void CmbMuezzin_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded || _isFilteringLocation || _settings == null) return;
            string selectedId = GetSelectedMuezzinId();
            UpdateMuezzinStatusLabel(selectedId);
        }

        private string GetSelectedMuezzinId()
        {
            if (CmbMuezzin?.SelectedItem is ComboBoxItem item && item.Tag is string id)
            {
                return id;
            }
            return MuezzinService.ChimeId;
        }

        private void UpdateMuezzinStatusLabel(string presetId)
        {
            if (TxtMuezzinStatus is not { } statusTxt) return;

            if (presetId == MuezzinService.ChimeId)
            {
                statusTxt.Text = "Ready offline ✓";
                statusTxt.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10B981"));
            }
            else if (presetId == MuezzinService.CustomId)
            {
                bool hasFile = !string.IsNullOrEmpty(_settings.CustomAthanFilePath) && File.Exists(_settings.CustomAthanFilePath);
                statusTxt.Text = hasFile ? "Custom file ready ✓" : "Select an .mp3 or .wav file below";
                statusTxt.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hasFile ? "#10B981" : "#F59E0B"));
            }
            else if (MuezzinService.IsCached(presetId))
            {
                statusTxt.Text = "Cached offline ✓";
                statusTxt.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10B981"));
            }
            else
            {
                statusTxt.Text = "Downloads & caches automatically on first play";
                statusTxt.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#94A3B8"));
            }
        }

        private void BtnBrowseAudio_Click(object sender, RoutedEventArgs e)
        {
            _isFileDialogOpen = true;
            try
            {
                var dialog = new OpenFileDialog
                {
                    Title = "Select Custom Athan Audio",
                    Filter = "Audio Files (*.mp3;*.wav)|*.mp3;*.wav|MP3 Files (*.mp3)|*.mp3|WAV Files (*.wav)|*.wav|All Files (*.*)|*.*"
                };

                if (dialog.ShowDialog() is true)
                {
                    _settings.CustomAthanFilePath = dialog.FileName;
                    txtAudioPath.Text = Path.GetFileName(dialog.FileName);
                    SelectMuezzinComboItem(MuezzinService.CustomId);
                    UpdateMuezzinStatusLabel(MuezzinService.CustomId);
                }
            }
            finally
            {
                _isFileDialogOpen = false;
            }
        }

        private void BtnResetAudio_Click(object sender, RoutedEventArgs e)
        {
            _settings.CustomAthanFilePath = null;
            _settings.SelectedMuezzin = MuezzinService.ChimeId;
            txtAudioPath.Text = "Built-in Harmonic Chime";
            SelectMuezzinComboItem(MuezzinService.ChimeId);
            UpdateMuezzinStatusLabel(MuezzinService.ChimeId);
        }

        private void SelectMuezzinComboItem(string presetId)
        {
            if (CmbMuezzin is not { } muezzinCmb) return;
            foreach (ComboBoxItem item in muezzinCmb.Items)
            {
                if (string.Equals(item.Tag?.ToString(), presetId, StringComparison.OrdinalIgnoreCase))
                {
                    muezzinCmb.SelectedItem = item;
                    break;
                }
            }
        }

        private void BtnTestAlert_Click(object sender, RoutedEventArgs e) => TriggerTestAlert();

        private async void TriggerTestAlert()
        {
            bool inActiveCall = _settings.SilentDuringCalls && _mediaAndCallService.IsMicrophoneInUse();
            string cityNote = inActiveCall ? $"{_settings.City} • Silent (call active)" : _settings.City;
            if (!_notificationService.SendPrayerToast(PrayerType.Dhuhr, "12:24", cityNote))
            {
                TrayIcon.ShowNotification("Dhuhr Prayer Time", $"It's time for Dhuhr (12:24) in {cityNote}");
            }
            if (!inActiveCall)
            {
                // Preview whichever Muezzin is currently selected in the Settings dropdown
                string previewId = _currentTab == AppTab.Settings
                    ? GetSelectedMuezzinId()
                    : MuezzinService.ResolveEffectiveId(_settings);

                if (TxtMuezzinStatus is { } statusTxt && previewId != MuezzinService.ChimeId && previewId != MuezzinService.CustomId && !MuezzinService.IsCached(previewId))
                {
                    statusTxt.Text = "Downloading Athan audio...";
                    statusTxt.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00D2B4"));
                }

                var previewSettings = new AppSettings
                {
                    SelectedMuezzin = previewId,
                    CustomAthanFilePath = _settings.CustomAthanFilePath,
                    UseFajrAthan = false
                };

                string? audioPath = await _muezzinService.EnsureAthanAudioPathAsync(previewSettings);
                UpdateMuezzinStatusLabel(previewId);

                if (_settings.AutoPauseMediaOnAthan)
                {
                    await _mediaAndCallService.PauseActiveMediaAsync();
                }
                _notificationService.PlayAthanAudio(audioPath, _settings.Volume);
            }
        }

        private void CmbLanguage_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded || _isFilteringLocation || _settings == null) return;
            string langCode = GetSelectedLanguageCode();
            LocalizationService.ApplyLanguage(langCode, this);
            UpdateUI();
        }

        private string GetSelectedLanguageCode()
        {
            if (CmbLanguage?.SelectedItem is ComboBoxItem item && item.Tag is string code)
            {
                return code;
            }
            return "en";
        }

        private void CmbTheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded || _isFilteringLocation || _settings == null) return;
            ThemeService.ApplyTheme(GetSelectedThemeMode());
        }

        private string GetSelectedThemeMode()
        {
            if (CmbTheme?.SelectedItem is ComboBoxItem item && item.Tag is string mode)
            {
                return mode;
            }
            return "dark";
        }

        private async void BtnSaveSettings_Click(object sender, RoutedEventArgs e)
        {
            string city = (cmbCity.SelectedItem as string ?? cmbCity.Text).Trim();
            string country = (cmbCountry.SelectedItem as string ?? cmbCountry.Text).Trim();

            if (string.IsNullOrEmpty(city) || string.IsNullOrEmpty(country))
            {
                System.Windows.MessageBox.Show("Please enter or select both City and Country.", "Waqt", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _settings.City = city;
            _settings.Country = country;
            _settings.TravelAutoDetectEnabled = ChkTravelAutoDetect?.IsChecked is true;
            _settings.CalculationMethod = GetSelectedMethodId();
            _settings.AsrJuristic = GetSelectedSchoolId();
            _settings.Language = GetSelectedLanguageCode();
            LocalizationService.ApplyLanguage(_settings.Language, this);
            _settings.ThemeMode = GetSelectedThemeMode();
            ThemeService.ApplyTheme(_settings.ThemeMode);
            _settings.Use12HourFormat = chk12HourFormat.IsChecked is true;
            _settings.ShowFastingCard = false;
            _settings.ShowDailyVerse = chkShowDailyVerse.IsChecked is true;
            _settings.ToastNotificationsEnabled = chkToastEnabled.IsChecked is true;
            _settings.PlayAthanEnabled = chkAthanEnabled.IsChecked is true;
            _settings.AutoPauseMediaOnAthan = ChkAutoPauseMedia?.IsChecked is true;
            _settings.AutoResumeMediaAfterAthan = ChkAutoResumeMedia?.IsChecked is true;
            _settings.SilentDuringCalls = ChkSilentDuringCalls?.IsChecked is true;
            _settings.SelectedMuezzin = GetSelectedMuezzinId();
            _settings.UseFajrAthan = ChkUseFajrAthan?.IsChecked is true;

            if (cmbPreReminder.SelectedItem is ComboBoxItem reminderItem &&
                int.TryParse(reminderItem.Tag?.ToString(), out int preMins))
            {
                _settings.PreReminderMinutes = preMins;
            }

            // Save offsets
            _settings.PrayerOffsets[PrayerType.Fajr] = (int)sliderOffsetFajr.Value;
            _settings.PrayerOffsets[PrayerType.Dhuhr] = (int)sliderOffsetDhuhr.Value;
            _settings.PrayerOffsets[PrayerType.Asr] = (int)sliderOffsetAsr.Value;
            _settings.PrayerOffsets[PrayerType.Maghrib] = (int)sliderOffsetMaghrib.Value;
            _settings.PrayerOffsets[PrayerType.Isha] = (int)sliderOffsetIsha.Value;

            bool startup = chkLaunchStartup.IsChecked is true;
            _settings.LaunchOnStartup = startup;
            StartupService.SetStartupEnabled(startup);

            bool hotkeyEnabled = ChkGlobalHotkey?.IsChecked is true;
            _settings.GlobalHotkeyEnabled = hotkeyEnabled;
            if (hotkeyEnabled)
            {
                (bool ok, string? err) = _hotkeyService.Register(_pendingModifiers, _pendingKey);
                if (ok)
                {
                    _settings.HotkeyModifiers = GlobalHotkeyService.SerializeModifiers(_pendingModifiers);
                    _settings.HotkeyKey = _pendingKey.ToString();
                    UpdateHotkeyStatus($"✓ Active: {GlobalHotkeyService.FormatHotkey(_pendingModifiers, _pendingKey)}", "#10B981");
                }
                else
                {
                    UpdateHotkeyStatus($"⚠ {err}", "#EF4444");
                }
            }
            else
            {
                _hotkeyService.Unregister();
                UpdateHotkeyStatus("Global shortcut disabled", "#64748B");
            }

            _settings.Save();
            _prayerEngine.SetPreReminderMinutes(_settings.PreReminderMinutes);
            _prayerEngine.SetPrayerOffsets(_settings.PrayerOffsets);

            await TriggerSyncAsync();

            lblSaveStatus.Visibility = Visibility.Visible;
            var statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
            statusTimer.Tick += (_, _) =>
            {
                lblSaveStatus.Visibility = Visibility.Collapsed;
                statusTimer.Stop();
                SwitchToTab(AppTab.Today);
            };
            statusTimer.Start();
        }

        private int GetSelectedMethodId()
        {
            if (cmbMethod.SelectedItem is ComboBoxItem item && int.TryParse(item.Tag?.ToString(), out int id))
            {
                return id;
            }
            return 13;
        }

        private int GetSelectedSchoolId()
        {
            if (cmbAsrSchool.SelectedItem is ComboBoxItem item && int.TryParse(item.Tag?.ToString(), out int id))
            {
                return id;
            }
            return 0;
        }
    }
