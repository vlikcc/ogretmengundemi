using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using OgretmenGundemi.Ortak;
using OgretmenGundemi.Veri;

namespace OgretmenGundemi.Hat;

/// <summary>Adım 1 ve 2: kaynağı tarar, yinelenen ve eski bağlantıları ayıklar, yenileri kuyruğa alır.</summary>
public class TaramaServisi(UygulamaDb db, Toplayici toplayici, AyarServisi ayarlar)
{
    public async Task<int> Tara(int kaynakId, CancellationToken iptal)
    {
        var k = await db.Kaynaklar.FindAsync([kaynakId], iptal);
        if (k is null) return 0;
        var sure = Stopwatch.StartNew();
        var eklenen = 0;
        string sonuc;
        try
        {
            using var zaman = CancellationTokenSource.CreateLinkedTokenSource(iptal);
            zaman.CancelAfter(TimeSpan.FromMinutes(k.Toplayici is ToplayiciTuru.Eric or ToplayiciTuru.Arama ? 5 : 1));
            var branslar = await db.Branslar.AsNoTracking().Where(b => b.Etkin).ToListAsync(iptal);
            if (k.Toplayici == ToplayiciTuru.Arama) branslar = await AzIcerikliBranslar(branslar, iptal);
            var adaylar = await toplayici.Topla(k, branslar, zaman.Token);
            eklenen = await Kuyruga(k, adaylar, iptal);
            sonuc = $"{adaylar.Count} bağlantı bulundu, {eklenen} yeni içerik kuyruğa alındı";
            k.HataSayisi = 0;
            k.SonHata = null;
            if (eklenen > 0) k.SonIcerik = DateTime.UtcNow;
        }
        catch (Exception h) when (!iptal.IsCancellationRequested && h is not DbUpdateException)
        {
            sonuc = Metin.Kes(h is OperationCanceledException ? "Kaynak zamanında yanıt vermedi." : h.Message, 400);
            k.HataSayisi++;
            k.SonHata = sonuc;
        }
        k.SonTarama = DateTime.UtcNow;
        // Üst üste hata veren kaynak giderek seyrek denenir, en çok günde bire iner.
        var saat = k.HataSayisi == 0 ? k.TaramaSaat : Math.Max(k.TaramaSaat, Math.Min(24, k.TaramaSaat * Math.Pow(2, Math.Min(5, k.HataSayisi - 1))));
        k.SonrakiTarama = DateTime.UtcNow.AddHours(saat);
        db.IslemKayitlari.Add(new IslemKaydi { Adim = "Toplama", KaynakId = k.Id, SureMs = (int)sure.ElapsedMilliseconds, Basarili = k.HataSayisi == 0, Sonuc = sonuc });
        await db.SaveChangesAsync(iptal);
        return eklenen;
    }

    /// <summary>Son 7 günde kendi alanından 5'ten az içeriği olan branşlar.</summary>
    private async Task<List<Brans>> AzIcerikliBranslar(List<Brans> branslar, CancellationToken iptal)
    {
        var esik = DateTime.UtcNow.AddDays(-7);
        var sayilar = await db.IcerikBranslari.Where(x => x.IlgiPuani >= 50 && x.Icerik.Durum == IcerikDurumu.Yayinda && x.Icerik.YayinaAlinma > esik)
            .GroupBy(x => x.BransId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, iptal);
        return branslar.Where(b => sayilar.GetValueOrDefault(b.Id) < 5).ToList();
    }

    private async Task<int> Kuyruga(Kaynak k, List<Aday> adaylar, CancellationToken iptal)
    {
        var gun = await ayarlar.Tam(k.Tur switch { IcerikTuru.Haber => "haberGunSiniri", IcerikTuru.Makale => "makaleGunSiniri", _ => "yayinGunSiniri" });
        var esik = DateTime.UtcNow.AddDays(-gun);
        var sinir = k.Toplayici is ToplayiciTuru.Eric or ToplayiciTuru.Arama ? 60 : await ayarlar.Tam("kaynakBasinaIcerik");
        var sozcukler = k.GenelYayin ? await EgitimSozcukleri(iptal) : null;

        // Tarihi gelecekte olan öğeler etkinlik duyurusudur (ör. web seminerleri), haber değildir.
        var uygun = adaylar.Where(a => a.Tarih is null || a.Tarih > esik && a.Tarih < DateTime.UtcNow.AddDays(1))
            .Where(a => sozcukler is null || Gecer(sozcukler, Metin.Sade(a.Baslik + " " + a.Kisa)))
            .OrderByDescending(a => a.Tarih ?? DateTime.MinValue).ToList();
        var n = 0;
        foreach (var a in uygun)
        {
            if (n >= sinir) break;
            var i = Olustur(k, a);
            if (await Var(i, iptal)) continue;
            db.Icerikler.Add(i);
            try { await db.SaveChangesAsync(iptal); n++; }
            catch (DbUpdateException) { db.Entry(i).State = EntityState.Detached; } // eşzamanlı tarama aynı adresi eklemiş
        }
        return n;
    }

    public static Icerik Olustur(Kaynak k, Aday a) => new()
    {
        KaynakId = k.Id,
        OzgunAdres = a.Adres,
        AdresAnahtari = Metin.AdresAnahtari(a.Adres),
        OzgunBaslik = Metin.Kes(a.Baslik, 400),
        BaslikAnahtari = Metin.BaslikAnahtari(a.Baslik),
        OzgunDil = a.Dil ?? k.Dil,
        Tur = k.Tur,
        YayinTarihi = a.Tarih,
        KaynakMetin = a.Metin,
        YalnizcaOzet = a.YalnizcaOzet,
        GorselKaynakAdresi = a.Gorsel,
        PdfAdresi = a.Pdf,
        YayimlayanKurum = a.Kurum is null ? null : Metin.Kes(a.Kurum, 200),
        YayinciAdi = a.Yayinci,
        DurumNotu = a.IpucuBrans is null ? null : "ipucu:" + a.IpucuBrans,
    };

    private Task<bool> Var(Icerik i, CancellationToken iptal)
    {
        var yakin = DateTime.UtcNow.AddDays(-60);
        return db.Icerikler.AnyAsync(x => x.AdresAnahtari == i.AdresAnahtari || i.BaslikAnahtari.Length > 15 && x.BaslikAnahtari == i.BaslikAnahtari && x.EklenmeTarihi > yakin, iptal);
    }

    private async Task<string[]> EgitimSozcukleri(CancellationToken iptal) =>
        (await db.Branslar.AsNoTracking().ToListAsync(iptal)).SelectMany(b => b.AnahtarSozcukler).Select(Metin.Sade)
            .Concat(["education", "school", "teacher", "teaching", "classroom", "student", "curriculum", "egitim", "ogretmen", "ogrenci"]).Distinct().ToArray();

    /// <summary>Sözcük başında eşleşme arar: "efl" sözcüğü "reflect" içinde bulunmaz.</summary>
    private static bool Gecer(string[] sozcukler, string metin) => sozcukler.Any(s =>
    {
        for (var i = metin.IndexOf(s, StringComparison.Ordinal); i >= 0; i = metin.IndexOf(s, i + 1, StringComparison.Ordinal))
            if (i == 0 || !char.IsLetterOrDigit(metin[i - 1])) return true;
        return false;
    });
}
