using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Waqt.Services;

public enum AdhkarCategory
{
    Morning,
    AfterSalah,
    BeforeSleep
}

public sealed record DhikrEntry(
    AdhkarCategory Category,
    string ArabicText,
    string EnglishText,
    string TurkishText,
    string Reference,
    int RepeatCount);

public sealed class DhikrDisplayItem
{
    public string ArabicText { get; init; } = string.Empty;
    public string Translation { get; init; } = string.Empty;
    public Visibility TranslationVisibility { get; init; } = Visibility.Visible;
    public string Reference { get; init; } = string.Empty;
    public string RepeatBadge { get; init; } = "×1";
    public string ClipboardText { get; init; } = string.Empty;
}

public static class AdhkarService
{
    private static readonly DhikrEntry[] AllEntries =
    [
        // ── Morning Adhkar (أذكار الصباح) ─────────────────────────────
        new(
            AdhkarCategory.Morning,
            "أَصْبَحْنَا وَأَصْبَحَ الْمُلْكُ لِلَّهِ، وَالْحَمْدُ لِلَّهِ، لَا إِلَهَ إِلَّا اللَّهُ وَحْدَهُ لَا شَرِيكَ لَهُ، لَهُ الْمُلْكُ وَلَهُ الْحَمْدُ وَهُوَ عَلَى كُلِّ شَيْءٍ قَدِيرٌ.",
            "We have reached the morning and at this very time all sovereignty belongs to Allah, and all praise is for Allah. None has the right to be worshipped except Allah alone, without partner; to Him belongs all sovereignty and praise, and He is over all things omnipotent.",
            "Biz de, bütün mülk de Allah'a ait olarak sabahladık. Hamd Allah'a mahsustur. Allah'tan başka ilah yoktur, O tektir, ortağı yoktur. Mülk O'nundur, hamd O'nadır ve O her şeye kadirdir.",
            "Sahih Muslim 2723",
            1),

        new(
            AdhkarCategory.Morning,
            "اللَّهُمَّ بِكَ أَصْبَحْنَا، وَبِكَ أَمْسَيْنَا، وَبِكَ نَحْيَا، وَبِكَ نَمُوتُ، وَإِلَيْكَ النُّشُورُ.",
            "O Allah, by You we enter the morning and by You we enter the evening, by You we live and by You we die, and to You is the final resurrection.",
            "Allah'ım! Senin yardımınla sabahladık, Senin yardımınla akşamladık. Seninle yaşar, Seninle ölürüz ve dönüş sanadır.",
            "Jami' at-Tirmidhi 3391",
            1),

        new(
            AdhkarCategory.Morning,
            "اللَّهُمَّ أَنْتَ رَبِّي لَا إِلَهَ إِلَّا أَنْتَ، خَلَقْتَنِي وَأَنَا عَبْدُكَ، وَأَنَا عَلَى عَهْدِكَ وَوَعْدِكَ مَا اسْتَطَعْتُ، أَعُوذُ بِكَ مِنْ شَرِّ مَا صَنَعْتُ، أَبُوءُ لَكَ بِنِعْمَتِكَ عَلَيَّ، وَأَبُوءُ بِذَنْبِي فَاغْفِرْ لِي فَإِنَّهُ لَا يَغْفِرُ الذُّنُوبَ إِلَّا أَنْتَ.",
            "O Allah, You are my Lord, none has the right to be worshipped except You. You created me and I am Your servant, and I abide by Your covenant and promise as best I can. I seek refuge in You from the evil of what I have done. I acknowledge Your favor upon me and I acknowledge my sin, so forgive me, for none forgives sins except You.",
            "Allah'ım! Sen benim Rabbimsin, Senden başka ilah yoktur. Beni Sen yarattın, ben Senin kulunum. Gücüm yettiğince Sana verdiğim söz ve ahit üzereyim. Yaptıklarımın şerrinden Sana sığınırım. Bana olan nimetlerini itiraf ediyor, günahlarımı da itiraf ediyorum; beni bağışla, çünkü günahları Senden başka bağışlayacak yoktur.",
            "Sahih al-Bukhari 6306",
            1),

        new(
            AdhkarCategory.Morning,
            "بِسْمِ اللَّهِ الَّذِي لَا يَضُرُّ مَعَ اسْمِهِ شَيْءٌ فِي الْأَرْضِ وَلَا فِي السَّمَاءِ وَهُوَ السَّمِيعُ الْعَلِيمُ.",
            "In the name of Allah, with whose name nothing can cause harm on earth or in the heavens, and He is the All-Hearing, the All-Knowing.",
            "İsmiyle birlikte yerde ve gökte hiçbir şeyin zarar veremeyeceği Allah'ın adıyla. O, hakkıyla işiten ve hakkıyla bilendir.",
            "Sunan Abi Dawud 5088",
            3),

        new(
            AdhkarCategory.Morning,
            "رَضِيتُ بِاللَّهِ رَبًّا، وَبِالْإِسْلَامِ دِينًا، وَبِمُحَمَّدٍ صَلَّى اللَّهُ عَلَيْهِ وَسَلَّمَ نَبِيًّا.",
            "I am pleased with Allah as my Lord, with Islam as my religion, and with Muhammad (peace be upon him) as my Prophet.",
            "Rab olarak Allah'tan, din olarak İslam'dan ve peygamber olarak Muhammed'den (s.a.v.) razı oldum.",
            "Sunan Abi Dawud 5072",
            3),

        new(
            AdhkarCategory.Morning,
            "يَا حَيُّ يَا قَيُّومُ بِرَحْمَتِكَ أَسْتَغِيثُ، أَصْلِحْ لِي شَأْنِي كُلَّهُ، وَلَا تَكِلْنِي إِلَى نَفْسِي طَرْفَةَ عَيْنٍ.",
            "O Ever-Living, O Sustainer of all existence, in Your mercy I seek relief. Set right all my affairs and do not leave me to myself even for the blink of an eye.",
            "Ey Hayy ve Kayyum olan Allah'ım! Rahmetinle yardım diliyorum. Bütün işlerimi düzelt ve beni göz açıp kapayıncaya kadar bile nefsime bırakma.",
            "Sunan al-Kubra (an-Nasa'i) 10330",
            1),

        new(
            AdhkarCategory.Morning,
            "سُبْحَانَ اللَّهِ وَبِحَمْدِهِ.",
            "Glory is to Allah and praise is to Him.",
            "Allah'ı hamd ile tesbih ederim (O her türlü eksiklikten münezzehtir).",
            "Sahih Muslim 2692",
            100),

        // ── After Salah (أذكار بعد الصلاة) ────────────────────────────
        new(
            AdhkarCategory.AfterSalah,
            "أَسْتَغْفِرُ اللَّهَ.",
            "I seek the forgiveness of Allah.",
            "Allah'tan bağışlanma dilerim.",
            "Sahih Muslim 591",
            3),

        new(
            AdhkarCategory.AfterSalah,
            "اللَّهُمَّ أَنْتَ السَّلَامُ وَمِنْكَ السَّلَامُ، تَبَارَكْتَ يَا ذَا الْجَلَالِ وَالْإِكْرَامِ.",
            "O Allah, You are Peace and from You comes peace. Blessed are You, O Possessor of majesty and honor.",
            "Allah'ım! Sen Selam'sın, selamet Sendendir. Ey celal ve ikram sahibi, Sen pek yücesin.",
            "Sahih Muslim 591",
            1),

        new(
            AdhkarCategory.AfterSalah,
            "اللَّهُمَّ أَعِنِّي عَلَى ذِكْرِكَ، وَشُكْرِكَ، وَحُسْنِ عِبَادَتِكَ.",
            "O Allah, help me to remember You, to give thanks to You, and to worship You in the best of manners.",
            "Allah'ım! Seni zikretmek, Sana şükretmek ve Sana güzelce ibadet etmek konusunda bana yardım et.",
            "Sunan Abi Dawud 1522",
            1),

        new(
            AdhkarCategory.AfterSalah,
            "اللَّهُ لَا إِلَهَ إِلَّا هُوَ الْحَيُّ الْقَيُّومُ ۚ لَا تَأْخُذُهُ سِنَةٌ وَلَا نَوْمٌ ۚ لَهُ مَا فِي السَّمَاوَاتِ وَمَا فِي الْأَرْضِ.",
            "Ayat al-Kursi: Allah — there is no deity except Him, the Ever-Living, the Sustainer of all existence. Neither drowsiness overtakes Him nor sleep. To Him belongs whatever is in the heavens and whatever is on the earth.",
            "Ayet-el Kürsi (başlangıç): Allah'tan başka ilah yoktur; O Hayy ve Kayyum'dur. O'nu ne uyuklama tutar ne de uyku. Göklerde ve yerde ne varsa O'nundur.",
            "Quran 2:255 (an-Nasa'i)",
            1),

        new(
            AdhkarCategory.AfterSalah,
            "سُبْحَانَ اللَّهِ.",
            "Glory be to Allah.",
            "Allah her türlü eksiklikten münezzehtir.",
            "Sahih Muslim 597",
            33),

        new(
            AdhkarCategory.AfterSalah,
            "الْحَمْدُ لِلَّهِ.",
            "All praise is due to Allah.",
            "Hamd Allah'a mahsustur.",
            "Sahih Muslim 597",
            33),

        new(
            AdhkarCategory.AfterSalah,
            "اللَّهُ أَكْبَرُ.",
            "Allah is the Greatest.",
            "Allah en büyüktür.",
            "Sahih Muslim 597",
            33),

        new(
            AdhkarCategory.AfterSalah,
            "لَا إِلَهَ إِلَّا اللَّهُ وَحْدَهُ لَا شَرِيكَ لَهُ، لَهُ الْمُلْكُ وَلَهُ الْحَمْدُ وَهُوَ عَلَى كُلِّ شَيْءٍ قَدِيرٌ.",
            "None has the right to be worshipped except Allah alone, without partner; to Him belongs all sovereignty and praise, and He is over all things omnipotent.",
            "Allah'tan başka ilah yoktur, O tektir, ortağı yoktur. Mülk O'nundur, hamd O'nadır ve O her şeye kadirdir.",
            "Sahih Muslim 597",
            1),

        // ── Before Sleep (أذكار النوم) ────────────────────────────────
        new(
            AdhkarCategory.BeforeSleep,
            "بِاسْمِكَ اللَّهُمَّ أَمُوتُ وَأَحْيَا.",
            "In Your name, O Allah, I die and I live.",
            "Allah'ım! Senin adınla ölür ve Senin adınla dirilirim.",
            "Sahih al-Bukhari 6324",
            1),

        new(
            AdhkarCategory.BeforeSleep,
            "بِاسْمِكَ رَبِّي وَضَعْتُ جَنْبِي، وَبِكَ أَرْفَعُهُ، فَإِنْ أَمْسَكْتَ نَفْسِي فَارْحَمْهَا، وَإِنْ أَرْسَلْتَهَا فَاحْفَظْهَا بِمَا تَحْفَظُ بِهِ عِبَادَكَ الصَّالِحِينَ.",
            "In Your name, my Lord, I lay my side down, and by You I raise it. If You take my soul, have mercy on it; and if You send it back, protect it as You protect Your righteous servants.",
            "Rabbim! Senin adınla yanımı yere koydum ve Seninle kaldıracağım. Eğer ruhumu alırsan ona merhamet et; geri gönderirsen salih kullarını koruduğun gibi onu koru.",
            "Sahih al-Bukhari 6320",
            1),

        new(
            AdhkarCategory.BeforeSleep,
            "اللَّهُمَّ قِنِي عَذَابَكَ يَوْمَ تَبْعَثُ عِبَادَكَ.",
            "O Allah, protect me from Your punishment on the Day You resurrect Your servants.",
            "Allah'ım! Kullarını dirilteceğin gün beni azabından koru.",
            "Sunan Abi Dawud 5045",
            3),

        new(
            AdhkarCategory.BeforeSleep,
            "سُبْحَانَ اللَّهِ (٣٣) • الْحَمْدُ لِلَّهِ (٣٣) • اللَّهُ أَكْبَرُ (٣٤).",
            "SubhanAllah (33 times), Alhamdulillah (33 times), Allahu Akbar (34 times) — Tasbih Fatimah before sleep.",
            "Sübhanallah (33), Elhamdülillah (33), Allahu Ekber (34) — Uyumadan önce Tesbih-i Fatıma.",
            "Sahih al-Bukhari 6318",
            1),

        new(
            AdhkarCategory.BeforeSleep,
            "اللَّهُمَّ أَسْلَمْتُ نَفْسِي إِلَيْكَ، وَفَوَّضْتُ أَمْرِي إِلَيْكَ، وَوَجَّهْتُ وَجْهِي إِلَيْكَ، وَأَلْجَأْتُ ظَهْرِي إِلَيْكَ، رَغْبَةً وَرَهْبَةً إِلَيْكَ، لَا مَلْجَأَ وَلَا مَنْجَا مِنْكَ إِلَّا إِلَيْكَ.",
            "O Allah, I submit my soul to You, entrust my affair to You, turn my face to You, and rely upon You in hope and fear of You. There is no refuge nor escape from You except in You.",
            "Allah'ım! Nefsimi Sana teslim ettim, işimi Sana bıraktım, yüzümü Sana çevirdim. Ümit ederek ve korkarak Sana sığındım. Senden başka sığınak ve kurtuluş yoktur.",
            "Sahih al-Bukhari 6311",
            1)
    ];

    public static List<DhikrDisplayItem> GetEntries(AdhkarCategory category, string languageCode)
    {
        bool isArabic = string.Equals(languageCode, "ar", System.StringComparison.OrdinalIgnoreCase);
        bool isTurkish = string.Equals(languageCode, "tr", System.StringComparison.OrdinalIgnoreCase);

        return AllEntries
            .Where(e => e.Category == category)
            .Select(e =>
            {
                string translation = isArabic ? string.Empty : isTurkish ? e.TurkishText : e.EnglishText;
                string repeatBadge = $"×{e.RepeatCount}";
                string clip = isArabic
                    ? $"{e.ArabicText}\n({e.Reference} • {repeatBadge})"
                    : $"{e.ArabicText}\n\n\"{translation}\"\n— {e.Reference} ({repeatBadge})";

                return new DhikrDisplayItem
                {
                    ArabicText = e.ArabicText,
                    Translation = translation,
                    TranslationVisibility = isArabic ? Visibility.Collapsed : Visibility.Visible,
                    Reference = e.Reference,
                    RepeatBadge = repeatBadge,
                    ClipboardText = clip
                };
            })
            .ToList();
    }
}
