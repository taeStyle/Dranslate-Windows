// 고른 글이 어떤 언어인지 알아낸다.
// 맥은 운영 체제의 언어 인식(NLLanguageRecognizer)을 썼지만 Windows 에는 쓸 만한 것이 없어서,
// 글자 모양(문자 체계)과 자주 나오는 낱말로 가늠한다. 목표 언어 규칙(EffectiveTarget)과 창 위 표시에만 쓴다.
using System.Text.RegularExpressions;

namespace Dranslate.Core;

public static partial class LanguageDetector
{
    // 간체에만 있는 흔한 글자와, 그에 맞는 번체 글자
    private const string SimplifiedOnly = "这们说个来时为国过发对经还没会学当么样让点头进现动东车长门问间见实开关书记觉认";
    private const string TraditionalOnly = "這們說個來時為國過發對經還沒會學當麼樣讓點頭進現動東車長門問間見實開關書記覺認";

    private const string VietnameseMarks = "ơưđăạảấầẩẫậắằẳẵặẹẻẽếềểễệỉịọỏốồổỗộớờởỡợụủứừửữựỳỵỷỹ";

    private static readonly Dictionary<string, string[]> StopWords = new()
    {
        ["en"] = ["the", "and", "is", "are", "of", "to", "in", "that", "it", "you", "for", "with", "this", "was", "on", "be", "have", "not", "what", "can", "your", "will", "from", "they", "we", "an", "or", "at", "by", "do", "if", "my", "has", "but", "i", "a"],
        ["fr"] = ["le", "la", "les", "et", "est", "des", "une", "un", "du", "que", "qui", "pas", "dans", "pour", "sur", "avec", "ce", "je", "vous", "nous", "il", "elle", "au", "aux", "mais", "très", "c'est", "être"],
        ["de"] = ["der", "die", "das", "und", "ist", "nicht", "ein", "eine", "ich", "sie", "es", "zu", "mit", "den", "dem", "von", "auf", "für", "auch", "sich", "wir", "sind", "wie", "aber", "noch", "nur", "wird"],
        ["es"] = ["el", "la", "los", "las", "y", "es", "de", "que", "en", "un", "una", "por", "con", "para", "no", "se", "lo", "su", "como", "pero", "más", "este", "esta", "muy", "está", "son", "yo"],
        ["it"] = ["il", "la", "di", "che", "è", "e", "un", "una", "per", "non", "sono", "gli", "le", "del", "della", "con", "si", "mi", "ho", "questo", "anche", "come", "ma", "nel", "alla", "io"],
        ["pt"] = ["o", "a", "os", "as", "de", "que", "é", "não", "um", "uma", "para", "com", "do", "da", "em", "se", "por", "mais", "como", "mas", "eu", "você", "isso", "ele", "ela", "são", "está"],
        ["nl"] = ["de", "het", "een", "en", "is", "van", "dat", "niet", "ik", "je", "op", "te", "zijn", "met", "voor", "er", "maar", "ook", "wat", "dit", "hij", "zij", "wij", "naar", "om"],
        ["id"] = ["yang", "dan", "di", "ini", "itu", "dengan", "untuk", "tidak", "dari", "dalam", "akan", "ada", "saya", "kami", "anda", "bisa", "juga", "ke", "pada", "karena", "atau", "sudah", "kita"],
        ["tr"] = ["ve", "bir", "bu", "da", "de", "için", "ile", "çok", "ne", "değil", "ben", "sen", "var", "yok", "gibi", "daha", "olarak", "ama", "mi", "ki", "o"],
        ["pl"] = ["i", "w", "nie", "na", "się", "jest", "to", "że", "z", "do", "jak", "ale", "co", "tak", "po", "od", "jestem", "być", "już", "czy", "dla", "o"],
        ["vi"] = ["và", "là", "của", "có", "không", "một", "những", "được", "cho", "này", "với", "các", "người", "tôi", "bạn", "trong", "đã", "để"],
    };

    // 그 언어에서만(또는 거의 그 언어에서만) 쓰는 글자
    private static readonly Dictionary<string, string> MarkLetters = new()
    {
        ["de"] = "äöüß",
        ["es"] = "ñ¿¡",
        ["pt"] = "ãõ",
        ["fr"] = "œ",
        ["tr"] = "ğış",
        ["pl"] = "ąęłńśźż",
    };

    [GeneratedRegex(@"[\p{L}']+")]
    private static partial Regex WordRegex();

    /// <summary>글의 언어. Languages.Codes 가운데 하나, 알 수 없으면 null.</summary>
    public static string? Detect(string text)
    {
        var t = text.Length > 2000 ? text[..2000] : text;
        int hangul = 0, kana = 0, han = 0, cyr = 0, arabic = 0, thai = 0, deva = 0, latin = 0;
        foreach (var c in t)
        {
            if (c is >= '가' and <= '힣' or >= 'ᄀ' and <= 'ᇿ' or >= '㄰' and <= '㆏') hangul++;
            else if (c is >= '぀' and <= 'ヿ') kana++;
            else if (c is >= '一' and <= '鿿' or >= '㐀' and <= '䶿') han++;
            else if (c is >= 'Ѐ' and <= 'ӿ') cyr++;
            else if (c is >= '؀' and <= 'ۿ') arabic++;
            else if (c is >= '฀' and <= '๿') thai++;
            else if (c is >= 'ऀ' and <= 'ॿ') deva++;
            else if (char.IsLetter(c) && c < 'ɐ' || c is >= 'Ḁ' and <= 'ỿ') latin++;
        }
        // 한글·한자 한 글자는 로마자 두세 글자만큼의 말을 담는다. 영어 낱말이 섞인 한국어 글을 영어로 보지 않게 무게를 준다.
        var cjk = (hangul + kana + han) * 2;
        var scripts = new (string Name, int Count)[]
        {
            ("cjk", cjk), ("cyr", cyr), ("ar", arabic), ("th", thai), ("hi", deva), ("latin", latin),
        };
        var top = scripts.MaxBy(s => s.Count);
        if (top.Count == 0) return null;

        switch (top.Name)
        {
            case "cjk":
                if (hangul > 0 && hangul >= kana) return "ko";
                if (kana > 0) return "ja";
                return Chinese(t);
            case "cyr":
                return t.IndexOfAny(['і', 'ї', 'є', 'ґ', 'І', 'Ї', 'Є', 'Ґ']) >= 0 ? "uk" : "ru";
            case "ar": return "ar";
            case "th": return "th";
            case "hi": return "hi";
        }
        return LatinLanguage(t);
    }

    private static string Chinese(string t)
    {
        int s = 0, tr = 0;
        foreach (var c in t)
        {
            if (SimplifiedOnly.Contains(c)) s++;
            else if (TraditionalOnly.Contains(c)) tr++;
        }
        return tr > s ? "zh-Hant" : "zh-Hans";
    }

    private static string? LatinLanguage(string t)
    {
        var lower = t.ToLowerInvariant();
        var words = WordRegex().Matches(lower).Select(m => m.Value).ToList();
        var score = StopWords.Keys.ToDictionary(k => k, _ => 0.0);
        foreach (var w in words)
            foreach (var (lang, list) in StopWords)
                if (Array.IndexOf(list, w) >= 0) score[lang] += 1;

        // 베트남어는 성조 표시가 많다
        var viMarks = lower.Count(c => VietnameseMarks.Contains(c));
        score["vi"] += viMarks * 1.5;
        foreach (var (lang, marks) in MarkLetters)
            score[lang] += lower.Count(c => marks.Contains(c)) * 1.5;

        var best = score.MaxBy(kv => kv.Value);
        if (best.Value > 0) return best.Key;
        // 아는 낱말이 하나도 없다: 영문자만 쓴 짧은 글은 영어로 본다
        return lower.All(c => c < 128) ? "en" : null;
    }
}
