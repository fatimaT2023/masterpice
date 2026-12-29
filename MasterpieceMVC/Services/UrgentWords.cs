using System.Text.RegularExpressions;

namespace MasterpieceMVC.Services;

/// <summary>
/// The many ways a parent says that a child is in danger now: trouble breathing, changed colour, not waking up, heavy bleeding,
/// something dangerous swallowed. Used before any model is asked (AiAssistantService.SafetyAnswerAsync).
/// It looks at groups of words, so "struggling to breathe" and "مش قادر ياخذ نفس" are found as well as "can't breathe".
/// When in doubt it says yes: an extra warning costs a moment, a missed one can cost much more.
/// </summary>
public static partial class UrgentWords
{
    public static bool Found(string text)
    {
        var plain = Plain(text);
        return English().IsMatch(plain) || Arabic().IsMatch(plain);
    }

    // One spelling for letters people write in different ways, without vowel marks.
    internal static string Plain(string text) => Marks().Replace(text.ToLowerInvariant(), "")
        .Replace('أ', 'ا').Replace('إ', 'ا').Replace('آ', 'ا').Replace('ى', 'ي').Replace('ة', 'ه').Replace('’', '\'').Replace('‘', '\'');

    [GeneratedRegex(@"[\u064B-\u0652\u0640]")]
    private static partial Regex Marks();

    [GeneratedRegex(@"\b(?:not|isn'?t|stop(?:s|ped)?|can ?'?t|cannot|couldn'?t|unable|barely|hardly|struggl\w+|trouble|difficult\w*|hard(?: time)?|problems?|gasping|fighting)(?: (?:to|for|with|in|is|he|she|his|her|even|properly|able|catch|a|when))* breath(?:e|ing)?\b"
        + @"|\bbreathing (?:is |very |really |so |too )*(?:hard|fast|heavily|badly|difficult|strange\w*)\b|\bshort(?:ness)? of breath\b|\bgasping for (?:air|breath)\b"
        + @"|\b(?:turn(?:s|ed|ing)?|went|gone|going) blue\b|\b(?:lips|face)(?: (?:is|are|look|looks|turned))? blue\b|\bblue lips\b"
        + @"|\b(?:won'?t|can ?'?t|cannot|not) (?:wake|waking) (?:him |her )?up\b(?! at night)|\bpassed out\b|\bfaint(?:ed|ing)\b"
        + @"|\b(?:severe|heavy) bleeding\b|\bbleeding (?:a lot|heavily|badly)\b|\bbleeding (?:won'?t|does ?n'?t|will not) stop\b"
        + @"|\bswallow(?:ed|ing)? (?:a |an |the |some |my )?(?:button )?(?:batter\w+|magnets?|bleach|pills?|tablets?|detergent)\b")]
    private static partial Regex English();

    [GeneratedRegex(@"(?:ما|مش|مو|لا|بطل|بطلت) ?(?:عم )?(?:قادر |قادره |يقدر |بيقدر |بتقدر )?(?:ب|بي|بت|ي|ت)?تنفس"
        + @"|(?:ما|مش|مو|لا) ?(?:عم )?(?:قادر |قادره |بيقدر |بتقدر )?(?:ب|بي|بت|ي|ت)اخ[ذد] ?نفس"
        + @"|(?:صعوبه|ضيق|مشكله|يعاني|بيعاني|بتعاني|بيتعب|بتتعب)(?: كبيره| قويه)? (?:ب|في |من |بال)?(?:ضيق )?(?:ال)?ت?نفس"
        + @"|نفس(?:ه|ها) (?:كثير |كتير )?(?:ضيق|مقطوع|انقطع|بينقطع|سريع)|ختنق|ختناق|تشنج|غاب عن الوعي|فقد(?:ت)? الوعي|فاقد(?:ه)? (?:ال)?وعي|مغمي علي|غمي علي"
        + @"|(?:صار|صارت|يصير|بصير|تصير|وجهه|وجهها|شفايفه|شفايفها|لونه|لونها) (?:لونه |لونها )?(?:ازرق|زرق)"
        + @"|نزيف (?:قوي|شديد)|(?:بلع|بلعت|ابتلع|ابتلعت) (?:ال)?(?:بطاريه|مغناطيس|كلور|حبوب|دوا)")]
    private static partial Regex Arabic();
}
