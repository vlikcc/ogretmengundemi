using System.Globalization;
using Microsoft.EntityFrameworkCore;
using OgretmenGundemi.Veri;

namespace OgretmenGundemi.Ortak;

public record AyarTanimi(string Anahtar, string Ad, string Aciklama, string Varsayilan, string Tur);

/// <summary>Yönetim panelinden değiştirilebilen çalışma ayarları.</summary>
public class AyarServisi(UygulamaDb db)
{
    public static readonly AyarTanimi[] Tanimlar =
    [
        new("gunlukYzSiniriUsd", "Günlük yapay zeka harcama sınırı (USD)", "Sınır aşılınca yeni içerik işleme ertesi güne kadar durur; yayındaki içerik etkilenmez.", "3", "sayi"),
        new("gorselKullan", "Haber görsellerini kullan", "Kapalıyken kartlarda, içerik sayfasında ve sunumlarda haber görseli gösterilmez, yeni görsel indirilmez.", "true", "acikKapali"),
        new("kaynakBasinaIcerik", "Bir taramada kaynak başına en fazla yeni içerik", "Yoğun kaynakların kuyruğu doldurmasını önler.", "8", "sayi"),
        new("haberGunSiniri", "Haberler için en fazla yaş (gün)", "Bu süreden eski haberler alınmaz.", "4", "sayi"),
        new("makaleGunSiniri", "Makaleler için en fazla yaş (gün)", "Bu süreden eski makaleler alınmaz.", "14", "sayi"),
        new("yayinGunSiniri", "Dergi, akademik çalışma ve rapor için en fazla yaş (gün)", "Bu süreden eski yayınlar alınmaz.", "180", "sayi"),
        new("raporSayfaSiniri", "Rapor başına okunacak en fazla sayfa", "Uzun raporların maliyetini sınırlar; sınırı aşan bölüm özetlenmez ve içerik sayfasında belirtilir.", "120", "sayi"),
        new("hassasSozcukler", "Hassas konu sözcükleri", "Başlığında bu sözcüklerden biri geçen içerik, yapay zeka işaretlemese de onay kuyruğuna düşer. Virgülle ayırın.",
            "sendika, grev, iş bırakma, seçim, siyasi parti, cumhurbaşkanı, milletvekili, chp, akp, ak parti, mhp, dem parti, iyi parti, terör, saldırı, silah, bıçak, cinayet, istismar, taciz, gözaltı, tutuklan, protesto, union, strike, election, shooting, terror, gun violence, sexual abuse, immigration raid", "metin"),
    ];

    private Dictionary<string, string>? _deger;

    private async Task<string> Oku(string anahtar)
    {
        _deger ??= await db.Ayarlar.AsNoTracking().ToDictionaryAsync(x => x.Anahtar, x => x.Deger);
        return _deger.GetValueOrDefault(anahtar) ?? Tanimlar.First(t => t.Anahtar == anahtar).Varsayilan;
    }

    public async Task<decimal> Sayi(string anahtar) => decimal.Parse(await Oku(anahtar), CultureInfo.InvariantCulture);
    public async Task<int> Tam(string anahtar) => (int)await Sayi(anahtar);
    public async Task<bool> Acik(string anahtar) => await Oku(anahtar) == "true";
    public async Task<string[]> Liste(string anahtar) =>
        (await Oku(anahtar)).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    public async Task<IReadOnlyList<object>> Tumu()
    {
        var liste = new List<object>();
        foreach (var t in Tanimlar) liste.Add(new { t.Anahtar, t.Ad, t.Aciklama, t.Tur, t.Varsayilan, Deger = await Oku(t.Anahtar) });
        return liste;
    }

    public async Task<string?> Yaz(string anahtar, string deger)
    {
        var t = Tanimlar.FirstOrDefault(x => x.Anahtar == anahtar);
        if (t is null) return "Böyle bir ayar yok.";
        deger = deger.Trim();
        if (t.Tur == "sayi")
        {
            deger = deger.Replace(',', '.');
            if (!decimal.TryParse(deger, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var s) || s < 0 || s > 100_000) return "Sıfır ya da daha büyük bir sayı yazın.";
        }
        if (t.Tur == "acikKapali" && deger is not ("true" or "false")) return "Geçersiz değer.";
        var a = await db.Ayarlar.FindAsync(anahtar);
        if (a is null) db.Ayarlar.Add(new Ayar { Anahtar = anahtar, Deger = deger }); else a.Deger = deger;
        await db.SaveChangesAsync();
        _deger = null;
        return null;
    }
}
