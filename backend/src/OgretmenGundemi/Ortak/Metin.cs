using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace OgretmenGundemi.Ortak;

public static partial class Metin
{
    public static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Türkçe karakter farkını yok eder: "Öğretmenliği" → "ogretmenligi". Prototipteki "sade" işlevinin karşılığıdır.</summary>
    public static string Sade(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var b = new StringBuilder(s.Length);
        foreach (var c in s.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            b.Append(c is 'ı' or 'I' ? 'i' : char.ToLowerInvariant(c));
        }
        return b.ToString();
    }

    public static string BaslikAnahtari(string baslik)
    {
        var s = HarfRakamDisi().Replace(Sade(baslik), "");
        return s.Length > 90 ? s[..90] : s;
    }

    /// <summary>Tamamı büyük harfle yazılmış başlığı Türkçe başlık düzenine çevirir; ötekilere dokunmaz.</summary>
    public static string BaslikDuzeni(string baslik)
    {
        var harf = baslik.Count(char.IsLetter);
        if (harf < 12 || baslik.Count(char.IsUpper) < harf * 0.8) return baslik;
        var ilk = true;
        return Sozcuk().Replace(baslik, m =>
        {
            var kucuk = m.Value.ToLower(Turkce);
            var bas = ilk;
            ilk = false;
            if (Kisaltmalar.Contains(m.Value)) return m.Value;
            return !bas && Baglaclar.Contains(kucuk) ? kucuk : char.ToUpper(kucuk[0], Turkce) + kucuk[1..];
        });
    }
    private static readonly HashSet<string> Kisaltmalar = ["MEB", "TTKB", "TÜBİTAK", "YÖK", "ÖSYM", "LGS", "YKS", "PISA", "TIMSS", "PIRLS", "STEM", "UNESCO", "OECD", "UNICEF", "ABD", "AB", "TBMM", "EBA", "RAM", "BİLSEM"];
    private static readonly HashSet<string> Baglaclar = ["ve", "ile", "veya", "ya", "da", "de", "ki", "için", "bir"];

    public static string Slug(string s) => HarfRakamDisi().Replace(Sade(s), "-").Trim('-');

    /// <summary>HTML etiketlerini ve varlıklarını temizler, boşlukları tekler.</summary>
    public static string Duz(string? html) =>
        string.IsNullOrEmpty(html) ? "" : Bosluk().Replace(WebUtility.HtmlDecode(Etiket().Replace(WebUtility.HtmlDecode(html), " ")), " ").Trim();

    /// <summary>Paragraf sonlarını koruyarak boşlukları sadeleştirir.</summary>
    public static string Paragrafli(string? s) =>
        string.IsNullOrEmpty(s) ? "" : CokSatir().Replace(YatayBosluk().Replace(s.Replace("\r", ""), " "), "\n\n").Trim();

    public static string Kes(string s, int n) => s.Length <= n ? s : s[..(n - 1)].TrimEnd() + "…";

    /// <summary>İzleme parametrelerini ve protokol farkını atar; aynı habere giden iki adres aynı anahtarı verir.</summary>
    public static string AdresAnahtari(string adres)
    {
        if (!Uri.TryCreate(adres, UriKind.Absolute, out var u)) return adres.ToLowerInvariant();
        var sunucu = u.Host.ToLowerInvariant();
        if (sunucu.StartsWith("www.")) sunucu = sunucu[4..];
        var sorgu = u.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => !IzlemeParametresi().IsMatch(p)).Order(StringComparer.Ordinal).ToArray();
        return sunucu + u.AbsolutePath.TrimEnd('/') + (sorgu.Length > 0 ? "?" + string.Join('&', sorgu) : "");
    }

    /// <summary>
    /// Arama sözcüklerini PostgreSQL tsquery'ye çevirir. Her sözcük önek olarak aranır; "matematiği" yazan
    /// "matematik"i de bulsun diye ünsüz yumuşaması için ikinci bir biçim eklenir.
    /// </summary>
    public static string? AramaSorgusu(string? q)
    {
        var parcalar = HarfRakam().Matches(Sade(q)).Select(m => m.Value).Where(x => x.Length > 1).Distinct().Take(8)
            .Select(x => "(" + string.Join(" | ", Bicimler(x).Select(y => y + ":*")) + ")").ToArray();
        return parcalar.Length == 0 ? null : string.Join(" & ", parcalar);
    }

    private static IEnumerable<string> Bicimler(string x)
    {
        yield return x;
        if (x.Length < 5) yield break;
        // Sondaki yaygın hâl ve iyelik eklerini at (matematigi → matematig, okullarda → okul).
        var kok = Ekler().Replace(x, "");
        if (kok.Length < 4) kok = x;
        if (kok != x) yield return kok;
        var son = kok[^1] switch { 'k' => 'g', 'g' => 'k', 'c' => 'c', 'p' => 'b', 'b' => 'p', 't' => 'd', 'd' => 't', _ => '\0' };
        if (son != '\0' && son != kok[^1]) yield return kok[..^1] + son;
    }

    [GeneratedRegex(@"[\p{L}\d]+(?:['’]\p{L}+)?")] private static partial Regex Sozcuk();
    [GeneratedRegex("[^a-z0-9]+")] private static partial Regex HarfRakamDisi();
    [GeneratedRegex("[a-z0-9]+")] private static partial Regex HarfRakam();
    [GeneratedRegex("<[^>]*>")] private static partial Regex Etiket();
    [GeneratedRegex(@"\s+")] private static partial Regex Bosluk();
    [GeneratedRegex(@"[^\S\n]+")] private static partial Regex YatayBosluk();
    [GeneratedRegex(@"\s*\n\s*(\n\s*)*")] private static partial Regex CokSatir();
    [GeneratedRegex("^(utm_[a-z]+|fbclid|gclid|mc_cid|mc_eid|ref|source|cmpid|ocid|at_[a-z]+)=", RegexOptions.IgnoreCase)] private static partial Regex IzlemeParametresi();
    [GeneratedRegex("(lar|ler)?(imiz|iniz|umuz|unuz)?(inda|inde|undan|unda|unde|indan|inden|lari|leri|lara|lere|larda|lerde|nin|nun|dan|den|tan|ten|da|de|ta|te|in|un|si|su|yi|yu|i|u|a|e)?$")] private static partial Regex Ekler();
}

public static class Zaman
{
    public static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
    public static DateTime Yerel(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Istanbul);
    public static DateOnly Bugun(DateTime? utc = null) => DateOnly.FromDateTime(Yerel(utc ?? DateTime.UtcNow));
    /// <summary>İstanbul'da verilen günün başlangıcının UTC karşılığı.</summary>
    public static DateTime GunBasi(DateOnly gun) => TimeZoneInfo.ConvertTimeToUtc(gun.ToDateTime(TimeOnly.MinValue), Istanbul);
    public static DateOnly HaftaBasi(DateOnly gun) => gun.AddDays(-(((int)gun.DayOfWeek + 6) % 7));
}
