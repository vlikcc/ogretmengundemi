using System.Text.RegularExpressions;
using OgretmenGundemi.Ortak;
using OgretmenGundemi.Veri;

namespace OgretmenGundemi.Hat.YapayZeka;

/// <summary>
/// Yapay zeka anahtarı olmadan bütün akışı gerçek haberlerle denemek için: Türkçe kaynaklardan cümle seçer,
/// anahtar sözcükle sınıflandırır, hiçbir şey yazmaz. Canlı ortamda açılamaz; içerikler arayüzde "deneme" diye işaretlenir.
/// </summary>
public partial class DenemeYazari : IIcerikYazari
{
    public const string Imza = "Deneme";
    private static readonly string[] Yz = ["yapay zeka", "chatgpt", "gemini", "sohbet robotu", "makine ogrenmesi"];

    public Task<YzSonuc<Siniflandirma>> Siniflandir(HamIcerik ham, IReadOnlyList<Brans> branslar, CancellationToken iptal)
    {
        var baslik = Metin.Sade(ham.Baslik);
        var metin = baslik + " " + Metin.Sade(ham.Metin);
        var ilgi = branslar
            .Select(b => new BransIlgisi(b.Kod, b.AnahtarSozcukler.Select(Metin.Sade).Sum(a => (baslik.Contains(a) ? 40 : 0) + Math.Min(3, Say(metin, a)) * 15) + (ham.IpucuBranslar.Contains(b.Kod) ? 60 : 0)))
            .Where(x => x.Puan >= 45).OrderByDescending(x => x.Puan).Take(4).Select(x => x with { Puan = Math.Min(100, Math.Max(50, x.Puan)) }).ToList();
        var yz = Yz.Any(baslik.Contains) || Yz.Sum(y => Say(metin, y)) >= 3;
        return Sonuc(new Siniflandirma(true, Tur(ham.Tur), yz, ilgi.Count == 0, ilgi, yz ? ["yapay zeka"] : [], false, "", ham.Dil));
    }

    public Task<YzSonuc<Yazi>> Yaz(HamIcerik ham, CancellationToken iptal)
    {
        var cumleler = ham.Metin.Split('\n').Where(p => p.Length > 60 && !Kunye().IsMatch(p)).SelectMany(p => CumleSonu().Split(p)).Select(c => c.Trim())
            .Where(c => c.Length is > 40 and < 320 && ".!?".Contains(c[^1]) && Metin.BaslikAnahtari(c) != Metin.BaslikAnahtari(ham.Baslik)).Distinct().ToList();
        if (cumleler.Count < 5) throw new YapayZekaHatasi("Deneme modunda yeterli cümle bulunamadı.");
        return Sonuc(new Yazi(Metin.BaslikDuzeni(ham.Baslik), string.Join(' ', cumleler.Take(2)), cumleler.Skip(2).Take(4).ToList(),
            "Deneme modu: bu cümleyi yapay zeka sağlayıcısı bağlanınca sistem yazar.", "", []));
    }

    public Task<YzSonuc<Denetim>> Denetle(HamIcerik ham, Yazi yazi, IReadOnlyList<string> supheli, CancellationToken iptal) =>
        Sonuc(new Denetim(supheli.Count == 0, supheli.Select(s => $"{s} kaynak metinde yok").ToList()));

    private static string Tur(IcerikTuru t) => char.ToLowerInvariant(t.ToString()[0]) + t.ToString()[1..];
    private static int Say(string metin, string aranan)
    {
        int n = 0, i = 0;
        while ((i = metin.IndexOf(aranan, i, StringComparison.Ordinal)) >= 0) { n++; i += aranan.Length; }
        return n;
    }
    private static Task<YzSonuc<T>> Sonuc<T>(T deger) => Task.FromResult(new YzSonuc<T>(deger, Imza, 0, 0, 0, 0));

    [GeneratedRegex(@"Oluşturulma Tarihi|Güncelleme\s*:|Yayın\s*:|^Haberler\s")] private static partial Regex Kunye();
    [GeneratedRegex(@"(?<!\b(?:Prof|Doç|Dr|Öğr|Gör|Arş|Uzm|Av|vb|vd|vs|bkz|No|St|Mr|Ms)\.)(?<=[a-zçğıöşü0-9""”’)]{2}[.!?…])\s+(?=[A-ZÇĞİÖŞÜ""“])")] private static partial Regex CumleSonu();
}
