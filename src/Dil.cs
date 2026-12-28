using System.Globalization;
using System.Text.Json;

namespace Kanko;

/// <summary>
/// Dil. Metinler kodda Türkçe durur, başka dilde karşılığı wwwroot/en.js'ten bulunur; sayfa da aynı dosyayı kullanır (lang.js).
/// Yeni metin L.T("…") ya da L.F($"…{değer}…") ile yazılır. Karşılıkta "|" varsa ilk parça 1 için, ikincisi öteki sayılar içindir.
/// </summary>
static class L
{
    static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR"), Gb = CultureInfo.GetCultureInfo("en-GB");
    static readonly Lazy<Dictionary<string, string>> Words = new(() => Log.Try("Çeviri", [], () =>
    {
        var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "wwwroot", "en.js"));
        return JsonSerializer.Deserialize<Dictionary<string, string>>(text[text.IndexOf('{')..(text.LastIndexOf('}') + 1)]) ?? [];
    }));
    /// <summary>"tr" ya da "en".</summary>
    public static string Lang { get; set; } = "tr";
    public static bool En => Lang == "en";
    public static CultureInfo Culture => En ? Gb : Tr;
    /// <summary>Kullanıcı daha seçmediyse Windows'un dili belirler.</summary>
    public static string Default => CultureInfo.InstalledUICulture.TwoLetterISOLanguageName == "tr" || CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr" ? "tr" : "en";

    public static string T(string text) => En ? Words.Value.GetValueOrDefault(text, text) : text;

    public static string F(FormattableString text)
    {
        if (!En) return text.ToString();
        var forms = Words.Value.GetValueOrDefault(text.Format, text.Format).Split('|');
        var one = forms.Length < 2 || text.GetArguments().Any(a => a is 1 or 1L);
        return string.Format(Gb, forms[one ? 0 : 1], text.GetArguments());
    }

    /// <summary>Yetkili yardımcı süreç dili bilmez, Türkçe yazar; gelen ileti burada çevrilir.</summary>
    public static string Relay(string text)
    {
        const string failed = "Sensörler okunamadı: ";
        return text.StartsWith(failed) ? F($"Sensörler okunamadı: {text[failed.Length..]}") : T(text);
    }
}
