using System;
using System.Collections.Generic;
using System.Windows;
using Waqt.Models;

namespace Waqt.Services;

/// <summary>
/// Manages multi-language localization (English, Arabic with RTL, Turkish)
/// using WPF DynamicResource dictionaries so the entire UI updates live without restarting.
/// </summary>
public static class LocalizationService
{
    private static ResourceDictionary? _activeLangDict;

    public static string CurrentLanguage { get; private set; } = "en";
    public static bool IsRtl => CurrentLanguage == "ar";

    private static readonly Dictionary<string, string> En = new()
    {
        // Nav & Tray
        ["Nav_Today"] = "Today",
        ["Nav_Qibla"] = "Qibla",
        ["Nav_Monthly"] = "Imsakiyah",
        ["Nav_Adhkar"] = "Adhkar",
        ["Nav_Settings"] = "Settings",
        ["Tray_Open"] = "Open Waqt",
        ["Tray_CopyToday"] = "Copy Today's Timetable",
        ["Tray_Refresh"] = "Refresh Timings",
        ["Tray_Mute"] = "Mute Athan",
        ["Tray_Unmute"] = "Unmute Athan",
        ["Tray_Test"] = "Test Notification & Athan",
        ["Tray_Settings"] = "Settings",
        ["Tray_Exit"] = "Exit Waqt",
        ["Tray_NextPrefix"] = "Next",

        // Dashboard
        ["Dash_NextPrayer"] = "NEXT PRAYER",
        ["Dash_NextBadge"] = "NEXT",
        ["Dash_AthanPlaying"] = "Athan audio is playing...",
        ["Dash_Stop"] = "Stop",
        ["Dash_UpdateBtn"] = "Update",
        ["Dash_TravelPrompt"] = "Moved to {0}, {1}?",
        ["Dash_TravelUpdate"] = "Switch City",
        ["Dash_Copied"] = "Copied! ✓",
        ["Dash_Online"] = "Online",
        ["Dash_Cached"] = "Cached",
        ["Dash_Calculated"] = "Calculated",

        // Prayers
        ["Prayer_Fajr"] = "Fajr",
        ["Prayer_Sunrise"] = "Sunrise",
        ["Prayer_Dhuhr"] = "Dhuhr",
        ["Prayer_Asr"] = "Asr",
        ["Prayer_Maghrib"] = "Maghrib",
        ["Prayer_Isha"] = "Isha",

        // Qibla
        ["Qibla_Title"] = "QIBLA COMPASS",
        ["Qibla_Subtitle"] = "Facing towards the Holy Kaaba in Makkah al-Mukarramah",
        ["Qibla_AlignedBanner"] = "YOU ARE FACING THE QIBLA ✓",
        ["Qibla_AlignedMsg"] = "You are directly facing the Holy Kaaba! ✓",
        ["Qibla_TurnRight"] = "Turn {0}° to your right to face the Kaaba",
        ["Qibla_TurnLeft"] = "Turn {0}° to your left to face the Kaaba",
        ["Qibla_Distance"] = "{0} km to Holy Kaaba, Makkah",
        ["Qibla_OrientationTitle"] = "DEVICE / ROOM ORIENTATION",
        ["Qibla_AlignBtn"] = "🎯 Align to Qibla",
        ["Qibla_Tip"] = "Tip: If your screen faces North (0°), turn towards the needle direction. Drag the slider to match your room direction.",
        ["Qibla_FaceN"] = "Facing North",
        ["Qibla_FaceNE"] = "Facing NE",
        ["Qibla_FaceE"] = "Facing East",
        ["Qibla_FaceSE"] = "Facing SE",
        ["Qibla_FaceS"] = "Facing South",
        ["Qibla_FaceSW"] = "Facing SW",
        ["Qibla_FaceW"] = "Facing West",
        ["Qibla_FaceNW"] = "Facing NW",
        ["Qibla_ModeCompass"] = "Compass",
        ["Qibla_ModeMap"] = "Path Map",
        ["Qibla_SensorLiveTrue"] = "Live Sensor (True N)",
        ["Qibla_SensorLiveMag"] = "Live Sensor (Mag N)",
        ["Qibla_SensorManual"] = "Manual Mode",
        ["Qibla_AccHigh"] = "High accuracy",
        ["Qibla_AccApprox"] = "Approx. accuracy",
        ["Qibla_AccLow"] = "Needs calibration",
        ["Qibla_CalibrateBtn"] = "Calibrate",
        ["Qibla_CalibrateTitle"] = "Compass Calibration",
        ["Qibla_CalibrateBody"] = "Move your device slowly in a figure-8 pattern away from metal, speakers, or magnets. On desktop PCs without a magnetometer, align the slider with your room's North.",
        ["Qibla_CalibrateClose"] = "Got it",
        ["Qibla_AlignedExact"] = "Exact Qibla lock ✓",
        ["Qibla_AtKaaba"] = "You are at Masjid al-Haram, Makkah",
        ["Qibla_NoCoordsMsg"] = "Location coordinates unavailable. Select a city or detect location.",
        ["Qibla_DetectBtn"] = "Detect",
        ["Qibla_Detecting"] = "Detecting…",
        ["Qibla_DetectFailed"] = "Could not detect location. Check network or pick a city in Settings.",
        ["Qibla_ChangeCityBtn"] = "Settings",
        ["Qibla_MapTitle"] = "Great-Circle Path to Makkah",
        ["Qibla_OpenMapBtn"] = "Open in Maps",
        ["Qibla_BearingLabel"] = "Bearing",
        ["Qibla_DistanceLabel"] = "Distance",
        ["Qibla_ProximityLabel"] = "Alignment",

        // Monthly
        ["Monthly_CopySchedule"] = "Copy Schedule",
        ["Monthly_ColDate"] = "DATE",
        ["Monthly_ColFajr"] = "FAJR",
        ["Monthly_ColSunrise"] = "SUNRISE",
        ["Monthly_ColDhuhr"] = "DHUHR",
        ["Monthly_ColAsr"] = "ASR",
        ["Monthly_ColMaghrib"] = "MAGHRIB",
        ["Monthly_ColIsha"] = "ISHA",
        ["Monthly_TitleFmt"] = "{0} Imsakiyah",

        // Adhkar
        ["Adhkar_Title"] = "DAILY ADHKAR & DUA",
        ["Adhkar_Subtitle"] = "Authentic remembrance for morning, after prayer, and sleep",
        ["Adhkar_Morning"] = "Morning",
        ["Adhkar_AfterSalah"] = "After Salah",
        ["Adhkar_Sleep"] = "Sleep",

        // Settings
        ["Set_LocationHeader"] = "LOCATION & CALCULATION",
        ["Set_Country"] = "Country",
        ["Set_City"] = "City",
        ["Set_AutoDetect"] = "Auto-Detect",
        ["Set_FetchVerify"] = "Fetch & Verify",
        ["Set_TravelAutoDetect"] = "Prompt to update prayer times when traveling",
        ["Set_MethodHeader"] = "CALCULATION METHOD & SCHOOL",
        ["Set_Method"] = "Calculation Method",
        ["Set_AsrSchool"] = "Asr Juristic Method",
        ["Set_DisplayHeader"] = "DISPLAY & CLOCK FORMATS",
        ["Set_Language"] = "Language / اللغة / Dil",
        ["Set_Theme"] = "Theme",
        ["Set_ThemeDark"] = "Dark",
        ["Set_ThemeLight"] = "Light",
        ["Set_ThemeSystem"] = "Follow Windows System",
        ["Set_12Hour"] = "12-Hour Clock Format (e.g. 05:21 AM)",
        ["Set_ShowVerse"] = "Show Daily Quran Ayah & Wisdom",
        ["Set_NotifHeader"] = "NOTIFICATIONS & ATHAN AUDIO",
        ["Set_Toast"] = "Windows 11 Toast Notifications",
        ["Set_PlayAthan"] = "Play Athan Audio at Prayer Time",
        ["Set_AutoPause"] = "Auto-pause media when Athan plays",
        ["Set_AutoResume"] = "Resume media after Athan finishes",
        ["Set_SilentCall"] = "Silent mode (toast only) during active calls",
        ["Set_PreReminder"] = "Pre-Prayer Reminder",
        ["Set_Muezzin"] = "Muezzin / Athan Sound",
        ["Set_UseFajrAthan"] = "Use Fajr Athan automatically at Fajr time",
        ["Set_CustomAudio"] = "Custom Athan Sound File (.mp3 / .wav)",
        ["Set_Browse"] = "Browse...",
        ["Set_ResetChime"] = "Reset to Chime",
        ["Set_TestAthan"] = "▶ Test / Preview Athan",
        ["Set_OffsetsHeader"] = "LOCAL MOSQUE MINUTE CALIBRATION (+/- MINS)",
        ["Set_OffsetsSub"] = "Fine-tune prayer times to match your local mosque:",
        ["Set_SystemHeader"] = "SYSTEM INTEGRATION",
        ["Set_LaunchStartup"] = "Launch Waqt automatically when Windows starts",
        ["Set_EnableHotkey"] = "Enable Global Shortcut to Open/Hide Waqt",
        ["Set_HotkeyLabel"] = "Global Shortcut (click box and press new key combo)",
        ["Set_Reset"] = "Reset",
        ["Set_CheckUpdates"] = "Check for Updates",
        ["Set_SaveApply"] = "Save & Apply Changes",
        ["Set_SavedMsg"] = "Settings saved & applied ✓"
    };

    private static readonly Dictionary<string, string> Ar = new()
    {
        // Nav & Tray
        ["Nav_Today"] = "اليوم",
        ["Nav_Qibla"] = "القبلة",
        ["Nav_Monthly"] = "الإمساكية",
        ["Nav_Adhkar"] = "الأذكار",
        ["Nav_Settings"] = "الإعدادات",
        ["Tray_Open"] = "فتح وقت",
        ["Tray_CopyToday"] = "نسخ مواقيت اليوم",
        ["Tray_Refresh"] = "تحديث المواقيت",
        ["Tray_Mute"] = "كتم الأذان",
        ["Tray_Unmute"] = "إلغاء كتم الأذان",
        ["Tray_Test"] = "تجربة الإشعار والأذان",
        ["Tray_Settings"] = "الإعدادات",
        ["Tray_Exit"] = "إغلاق وقت",
        ["Tray_NextPrefix"] = "القادم",

        // Dashboard
        ["Dash_NextPrayer"] = "الصلاة القادمة",
        ["Dash_NextBadge"] = "التالي",
        ["Dash_AthanPlaying"] = "الأذان يصدح الآن...",
        ["Dash_Stop"] = "إيقاف",
        ["Dash_UpdateBtn"] = "تحديث",
        ["Dash_TravelPrompt"] = "هل انتقلت إلى {0}، {1}؟",
        ["Dash_TravelUpdate"] = "تغيير المدينة",
        ["Dash_Copied"] = "تم النسخ! ✓",
        ["Dash_Online"] = "متصل",
        ["Dash_Cached"] = "محفوظ",
        ["Dash_Calculated"] = "محسوب",

        // Prayers
        ["Prayer_Fajr"] = "الفجر",
        ["Prayer_Sunrise"] = "الشروق",
        ["Prayer_Dhuhr"] = "الظهر",
        ["Prayer_Asr"] = "العصر",
        ["Prayer_Maghrib"] = "المغرب",
        ["Prayer_Isha"] = "العشاء",

        // Qibla
        ["Qibla_Title"] = "بوصلة القبلة",
        ["Qibla_Subtitle"] = "الاتجاه نحو الكعبة المشرفة في مكة المكرمة",
        ["Qibla_AlignedBanner"] = "أنت تتجه نحو القبلة ✓",
        ["Qibla_AlignedMsg"] = "أنت تتجه مباشرة نحو الكعبة المشرفة! ✓",
        ["Qibla_TurnRight"] = "استدر {0}° إلى اليمين للتوجه نحو الكعبة",
        ["Qibla_TurnLeft"] = "استدر {0}° إلى اليسار للتوجه نحو الكعبة",
        ["Qibla_Distance"] = "{0} كم إلى الكعبة المشرفة، مكة",
        ["Qibla_OrientationTitle"] = "اتجاه الجهاز / الغرفة",
        ["Qibla_AlignBtn"] = "🎯 محاذاة للقبلة",
        ["Qibla_Tip"] = "تلميح: إذا كانت شاشتك تتجه للشمال (0°)، فاتجه نحو السهم. حرّك الشريط ليطابق اتجاه غرفتك.",
        ["Qibla_FaceN"] = "نحو الشمال",
        ["Qibla_FaceNE"] = "شمال شرق",
        ["Qibla_FaceE"] = "نحو الشرق",
        ["Qibla_FaceSE"] = "جنوب شرق",
        ["Qibla_FaceS"] = "نحو الجنوب",
        ["Qibla_FaceSW"] = "جنوب غرب",
        ["Qibla_FaceW"] = "نحو الغرب",
        ["Qibla_FaceNW"] = "شمال غرب",
        ["Qibla_ModeCompass"] = "البوصلة",
        ["Qibla_ModeMap"] = "المسار",
        ["Qibla_SensorLiveTrue"] = "مستشعر حي (شمال حقيقي)",
        ["Qibla_SensorLiveMag"] = "مستشعر حي (مغناطيسي)",
        ["Qibla_SensorManual"] = "وضع يدوي",
        ["Qibla_AccHigh"] = "دقة عالية",
        ["Qibla_AccApprox"] = "دقة تقريبية",
        ["Qibla_AccLow"] = "يلزم المعايرة",
        ["Qibla_CalibrateBtn"] = "معايرة",
        ["Qibla_CalibrateTitle"] = "معايرة البوصلة",
        ["Qibla_CalibrateBody"] = "حرّك جهازك ببطء على شكل رقم 8 بعيداً عن المعادن والسماعات والمغناطيس. على الحواسيب المكتبية بدون مستشعر، اضبط الشريط حسب اتجاه الشمال في غرفتك.",
        ["Qibla_CalibrateClose"] = "حسناً",
        ["Qibla_AlignedExact"] = "تطابق تام مع القبلة ✓",
        ["Qibla_AtKaaba"] = "أنت في رحاب المسجد الحرام، مكة المكرمة",
        ["Qibla_NoCoordsMsg"] = "إحداثيات الموقع غير متوفرة. اختر مدينة أو حدّد موقعك.",
        ["Qibla_DetectBtn"] = "تحديد",
        ["Qibla_Detecting"] = "جاري التحديد…",
        ["Qibla_DetectFailed"] = "تعذّر تحديد الموقع. تحقق من الاتصال أو اختر مدينة من الإعدادات.",
        ["Qibla_ChangeCityBtn"] = "الإعدادات",
        ["Qibla_MapTitle"] = "المسار الجيوديسي نحو مكة",
        ["Qibla_OpenMapBtn"] = "فتح في الخرائط",
        ["Qibla_BearingLabel"] = "الزاوية",
        ["Qibla_DistanceLabel"] = "المسافة",
        ["Qibla_ProximityLabel"] = "المحاذاة",

        // Monthly
        ["Monthly_CopySchedule"] = "نسخ الجدول",
        ["Monthly_ColDate"] = "التاريخ",
        ["Monthly_ColFajr"] = "الفجر",
        ["Monthly_ColSunrise"] = "الشروق",
        ["Monthly_ColDhuhr"] = "الظهر",
        ["Monthly_ColAsr"] = "العصر",
        ["Monthly_ColMaghrib"] = "المغرب",
        ["Monthly_ColIsha"] = "العشاء",
        ["Monthly_TitleFmt"] = "إمساكية {0}",

        // Adhkar
        ["Adhkar_Title"] = "الأذكار والأدعية اليومية",
        ["Adhkar_Subtitle"] = "أذكار مأثورة للصباح وبعد الصلاة وقبل النوم",
        ["Adhkar_Morning"] = "الصباح",
        ["Adhkar_AfterSalah"] = "بعد الصلاة",
        ["Adhkar_Sleep"] = "النوم",

        // Settings
        ["Set_LocationHeader"] = "الموقع والحساب",
        ["Set_Country"] = "الدولة",
        ["Set_City"] = "المدينة",
        ["Set_AutoDetect"] = "تحديد تلقائي",
        ["Set_FetchVerify"] = "جلب وتحقق",
        ["Set_TravelAutoDetect"] = "تنبيهي لتحديث المواقيت عند السفر",
        ["Set_MethodHeader"] = "طريقة الحساب والمذهب",
        ["Set_Method"] = "طريقة الحساب",
        ["Set_AsrSchool"] = "مذهب صلاة العصر",
        ["Set_DisplayHeader"] = "العرض وتنسيق الساعة",
        ["Set_Language"] = "اللغة / Language",
        ["Set_Theme"] = "المظهر",
        ["Set_ThemeDark"] = "داكن",
        ["Set_ThemeLight"] = "فاتح",
        ["Set_ThemeSystem"] = "تلقائي (مظهر ويندوز)",
        ["Set_12Hour"] = "نظام 12 ساعة (مثال: 05:21 ص)",
        ["Set_ShowVerse"] = "إظهار آية اليوم القرآنية",
        ["Set_NotifHeader"] = "الإشعارات وصوت الأذان",
        ["Set_Toast"] = "إشعارات ويندوز 11",
        ["Set_PlayAthan"] = "تشغيل صوت الأذان عند دخول الوقت",
        ["Set_AutoPause"] = "إيقاف الوسائط تلقائياً أثناء الأذان",
        ["Set_AutoResume"] = "استئناف الوسائط بعد انتهاء الأذان",
        ["Set_SilentCall"] = "وضع صامت (إشعار فقط) أثناء المكالمات",
        ["Set_PreReminder"] = "التنبيه قبل الصلاة",
        ["Set_Muezzin"] = "المؤذن / صوت الأذان",
        ["Set_UseFajrAthan"] = "استخدام أذان الفجر تلقائياً لصلاة الفجر",
        ["Set_CustomAudio"] = "ملف أذان مخصص (.mp3 / .wav)",
        ["Set_Browse"] = "استعراض...",
        ["Set_ResetChime"] = "استعادة النغمة الافتراضية",
        ["Set_TestAthan"] = "▶ تجربة / معاينة الأذان",
        ["Set_OffsetsHeader"] = "ضبط الدقائق لمسجدك المحلي (+/- دقيقة)",
        ["Set_OffsetsSub"] = "عدّل الأوقات بدقة لتطابق مسجد الحي:",
        ["Set_SystemHeader"] = "تكامل النظام",
        ["Set_LaunchStartup"] = "تشغيل وقت تلقائياً عند بدء ويندوز",
        ["Set_EnableHotkey"] = "تفعيل اختصار لوحة المفاتيح لفتح/إخفاء وقت",
        ["Set_HotkeyLabel"] = "الاختصار العام (اضغط المربع ثم أدخل الاختصار)",
        ["Set_Reset"] = "إعادة تعيين",
        ["Set_CheckUpdates"] = "التحقق من التحديثات",
        ["Set_SaveApply"] = "حفظ وتطبيق التغييرات",
        ["Set_SavedMsg"] = "تم حفظ وتطبيق الإعدادات ✓"
    };

    private static readonly Dictionary<string, string> Tr = new()
    {
        // Nav & Tray
        ["Nav_Today"] = "Bugün",
        ["Nav_Qibla"] = "Kıble",
        ["Nav_Monthly"] = "İmsakiye",
        ["Nav_Adhkar"] = "Zikir",
        ["Nav_Settings"] = "Ayarlar",
        ["Tray_Open"] = "Waqt'ı Aç",
        ["Tray_CopyToday"] = "Bugünün Vakitlerini Kopyala",
        ["Tray_Refresh"] = "Vakitleri Yenile",
        ["Tray_Mute"] = "Ezanı Sessize Al",
        ["Tray_Unmute"] = "Ezan Sesini Aç",
        ["Tray_Test"] = "Bildirim ve Ezanı Test Et",
        ["Tray_Settings"] = "Ayarlar",
        ["Tray_Exit"] = "Çıkış",
        ["Tray_NextPrefix"] = "Sıradaki",

        // Dashboard
        ["Dash_NextPrayer"] = "SIRADAKİ VAKİT",
        ["Dash_NextBadge"] = "SIRADAKİ",
        ["Dash_AthanPlaying"] = "Ezan okunuyor...",
        ["Dash_Stop"] = "Durdur",
        ["Dash_UpdateBtn"] = "Güncelle",
        ["Dash_TravelPrompt"] = "{0}, {1} konumuna mı geçtiniz?",
        ["Dash_TravelUpdate"] = "Şehri Değiştir",
        ["Dash_Copied"] = "Kopyalandı! ✓",
        ["Dash_Online"] = "Çevrimiçi",
        ["Dash_Cached"] = "Önbellek",
        ["Dash_Calculated"] = "Hesaplandı",

        // Prayers
        ["Prayer_Fajr"] = "İmsak",
        ["Prayer_Sunrise"] = "Güneş",
        ["Prayer_Dhuhr"] = "Öğle",
        ["Prayer_Asr"] = "İkindi",
        ["Prayer_Maghrib"] = "Akşam",
        ["Prayer_Isha"] = "Yatsı",

        // Qibla
        ["Qibla_Title"] = "KIBLE PUSULASI",
        ["Qibla_Subtitle"] = "Mekke-i Mükerreme'deki Kabe-i Muazzama yönü",
        ["Qibla_AlignedBanner"] = "KIBLE YÖNÜNÜZ DOĞRU ✓",
        ["Qibla_AlignedMsg"] = "Doğrudan Kabe-i Muazzama'ya yöneldiniz! ✓",
        ["Qibla_TurnRight"] = "Kabe'ye dönmek için {0}° sağa dönün",
        ["Qibla_TurnLeft"] = "Kabe'ye dönmek için {0}° sola dönün",
        ["Qibla_Distance"] = "Kabe-i Muazzama'ya {0} km",
        ["Qibla_OrientationTitle"] = "CİHAZ / ODA YÖNÜ",
        ["Qibla_AlignBtn"] = "🎯 Kıbleye Hizala",
        ["Qibla_Tip"] = "İpucu: Ekranınız Kuzeye (0°) bakıyorsa ibre yönüne dönün. Odanızın yönünü ayarlamak için kaydırıcıyı kullanın.",
        ["Qibla_FaceN"] = "Kuzeye Bakıyor",
        ["Qibla_FaceNE"] = "Kuzeydoğu",
        ["Qibla_FaceE"] = "Doğuya Bakıyor",
        ["Qibla_FaceSE"] = "Güneydoğu",
        ["Qibla_FaceS"] = "Güneye Bakıyor",
        ["Qibla_FaceSW"] = "Güneybatı",
        ["Qibla_FaceW"] = "Batıya Bakıyor",
        ["Qibla_FaceNW"] = "Kuzeybatı",
        ["Qibla_ModeCompass"] = "Pusula",
        ["Qibla_ModeMap"] = "Rota",
        ["Qibla_SensorLiveTrue"] = "Canlı Sensör (Gerçek K)",
        ["Qibla_SensorLiveMag"] = "Canlı Sensör (Manyetik)",
        ["Qibla_SensorManual"] = "Manuel Mod",
        ["Qibla_AccHigh"] = "Yüksek doğruluk",
        ["Qibla_AccApprox"] = "Yaklaşık doğruluk",
        ["Qibla_AccLow"] = "Kalibrasyon gerekli",
        ["Qibla_CalibrateBtn"] = "Kalibre Et",
        ["Qibla_CalibrateTitle"] = "Pusula Kalibrasyonu",
        ["Qibla_CalibrateBody"] = "Cihazınızı metal, hoparlör ve mıknatıslardan uzakta yavaşça 8 şeklinde hareket ettirin. Manyetometresi olmayan masaüstü bilgisayarlarda kaydırıcıyı odanızın kuzeyine hizalayın.",
        ["Qibla_CalibrateClose"] = "Anladım",
        ["Qibla_AlignedExact"] = "Tam Kıble Hizası ✓",
        ["Qibla_AtKaaba"] = "Mescid-i Haram, Mekke konumundasınız",
        ["Qibla_NoCoordsMsg"] = "Konum koordinatları bulunamadı. Şehir seçin veya otomatik bulun.",
        ["Qibla_DetectBtn"] = "Bul",
        ["Qibla_Detecting"] = "Bulunuyor…",
        ["Qibla_DetectFailed"] = "Konum belirlenemedi. Bağlantıyı kontrol edin veya Ayarlardan seçin.",
        ["Qibla_ChangeCityBtn"] = "Ayarlar",
        ["Qibla_MapTitle"] = "Mekke'ye Büyük Daire Rotası",
        ["Qibla_OpenMapBtn"] = "Haritada Aç",
        ["Qibla_BearingLabel"] = "Açı",
        ["Qibla_DistanceLabel"] = "Mesafe",
        ["Qibla_ProximityLabel"] = "Hizalama",

        // Monthly
        ["Monthly_CopySchedule"] = "Takvimi Kopyala",
        ["Monthly_ColDate"] = "TARİH",
        ["Monthly_ColFajr"] = "İMSAK",
        ["Monthly_ColSunrise"] = "GÜNEŞ",
        ["Monthly_ColDhuhr"] = "ÖĞLE",
        ["Monthly_ColAsr"] = "İKİNDİ",
        ["Monthly_ColMaghrib"] = "AKŞAM",
        ["Monthly_ColIsha"] = "YATSI",
        ["Monthly_TitleFmt"] = "{0} İmsakiyesi",

        // Adhkar
        ["Adhkar_Title"] = "GÜNLÜK ZİKİR VE DUALAR",
        ["Adhkar_Subtitle"] = "Sabah, namaz sonrası ve uyku öncesi sahih zikirler",
        ["Adhkar_Morning"] = "Sabah",
        ["Adhkar_AfterSalah"] = "Namaz Sonrası",
        ["Adhkar_Sleep"] = "Uyku Öncesi",

        // Settings
        ["Set_LocationHeader"] = "KONUM VE HESAPLAMA",
        ["Set_Country"] = "Ülke",
        ["Set_City"] = "Şehir",
        ["Set_AutoDetect"] = "Otomatik Bul",
        ["Set_FetchVerify"] = "Getir ve Doğrula",
        ["Set_TravelAutoDetect"] = "Seyahat ederken konum değişikliğini algıla",
        ["Set_MethodHeader"] = "HESAPLAMA YÖNTEMİ VE MEZHEP",
        ["Set_Method"] = "Hesaplama Yöntemi",
        ["Set_AsrSchool"] = "İkindi (Asr) Mezhebi",
        ["Set_DisplayHeader"] = "GÖRÜNÜM VE SAAT BİÇİMİ",
        ["Set_Language"] = "Dil / Language",
        ["Set_Theme"] = "Tema",
        ["Set_ThemeDark"] = "Koyu",
        ["Set_ThemeLight"] = "Açık",
        ["Set_ThemeSystem"] = "Windows Sistemini İzle",
        ["Set_12Hour"] = "12 Saat Biçimi (örn. 05:21 ÖÖ)",
        ["Set_ShowVerse"] = "Günün Ayetini Göster",
        ["Set_NotifHeader"] = "BİLDİRİMLER VE EZAN SESİ",
        ["Set_Toast"] = "Windows 11 Bildirimleri",
        ["Set_PlayAthan"] = "Vakit Geldiğinde Ezan Oku",
        ["Set_AutoPause"] = "Ezan okunurken medyayı otomatik duraklat",
        ["Set_AutoResume"] = "Ezan bitince medyayı devam ettir",
        ["Set_SilentCall"] = "Aktif aramalarda sessiz mod (yalnızca bildirim)",
        ["Set_PreReminder"] = "Vakit Öncesi Hatırlatma",
        ["Set_Muezzin"] = "Müezzin / Ezan Sesi",
        ["Set_UseFajrAthan"] = "Sabah namazında otomatik Sabah Ezanı oku",
        ["Set_CustomAudio"] = "Özel Ezan Dosyası (.mp3 / .wav)",
        ["Set_Browse"] = "Gözat...",
        ["Set_ResetChime"] = "Varsayılan Sese Sıfırla",
        ["Set_TestAthan"] = "▶ Ezanı Test Et",
        ["Set_OffsetsHeader"] = "YEREL CAMİ DAKİKA AYARI (+/- DK)",
        ["Set_OffsetsSub"] = "Vakitleri yerel caminizle eşleştirin:",
        ["Set_SystemHeader"] = "SİSTEM ENTEGRASYONU",
        ["Set_LaunchStartup"] = "Windows başladığında Waqt'ı otomatik başlat",
        ["Set_EnableHotkey"] = "Waqt'ı Aç/Gizle için Genel Kısayol Tuşu",
        ["Set_HotkeyLabel"] = "Genel Kısayol (kutuya tıklayıp tuşlara basın)",
        ["Set_Reset"] = "Sıfırla",
        ["Set_CheckUpdates"] = "Güncellemeleri Denetle",
        ["Set_SaveApply"] = "Kaydet ve Uygula",
        ["Set_SavedMsg"] = "Ayarlar kaydedildi ve uygulandı ✓"
    };

    public static void ApplyLanguage(string? languageCode, Window? mainWindow = null)
    {
        CurrentLanguage = languageCode?.ToLowerInvariant() switch
        {
            "ar" => "ar",
            "tr" => "tr",
            _ => "en"
        };

        Dictionary<string, string> source = CurrentLanguage switch
        {
            "ar" => Ar,
            "tr" => Tr,
            _ => En
        };

        var newDict = new ResourceDictionary();
        foreach (var kvp in source)
        {
            newDict[$"Loc_{kvp.Key}"] = kvp.Value;
        }

        if (System.Windows.Application.Current != null)
        {
            var merged = System.Windows.Application.Current.Resources.MergedDictionaries;
            if (_activeLangDict != null)
            {
                merged.Remove(_activeLangDict);
            }
            merged.Add(newDict);
            _activeLangDict = newDict;
        }

        if (mainWindow != null)
        {
            mainWindow.FlowDirection = IsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        }
    }

    public static string Get(string key)
    {
        Dictionary<string, string> source = CurrentLanguage switch
        {
            "ar" => Ar,
            "tr" => Tr,
            _ => En
        };

        if (source.TryGetValue(key, out string? val)) return val;
        if (En.TryGetValue(key, out string? fallback)) return fallback;
        return key;
    }

    public static string Format(string key, params object[] args)
    {
        return string.Format(Get(key), args);
    }

    public static string GetPrayerName(PrayerType type)
    {
        return Get($"Prayer_{type}");
    }
}
