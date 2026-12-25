using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OgretmenGundemi.Hat.YapayZeka;
using OgretmenGundemi.Ortak;
using OgretmenGundemi.Veri;

namespace OgretmenGundemi.Hat;

/// <summary>Yapay zeka hizmetine ulaşılamıyor; içerik kuyruğa geri döner, işleyici bir süre bekler.</summary>
public class HizmetHatasi(string mesaj, Exception ic) : Exception(mesaj, ic);

/// <summary>Adım 3-7: tam metin, sınıflandırma, yazım, kalite kapısı ve yayın.</summary>
public class Isleyici(UygulamaDb db, TamMetin tamMetin, IIcerikYazari yazar, GorselServisi gorsel, AyarServisi ayarlar, IOptions<YapayZekaAyari> yz)
{
    private const int AzamiDeneme = 4;

    public async Task<bool> SinirAsildi(CancellationToken iptal = default)
    {
        var sinir = await ayarlar.Sayi("gunlukYzSiniriUsd");
        return await BugunkuMaliyet(iptal) >= sinir && !yz.Value.Deneme;
    }

    public Task<decimal> BugunkuMaliyet(CancellationToken iptal = default)
    {
        var bas = Zaman.GunBasi(Zaman.Bugun());
        return db.IslemKayitlari.Where(x => x.Tarih >= bas).SumAsync(x => x.MaliyetUsd, iptal);
    }

    /// <summary>
    /// Kuyruktan bir içerik ayırır. Ayırma 20 dakika geçerlidir; işleyici çökerse içerik kendiliğinden kuyruğa döner.
    /// Üç seferden birinde akademik çalışma, dergi ve raporlara öncelik verilir; yoksa sınır hep taze haberlere harcanırdı.
    /// </summary>
    public async Task<Guid?> Ayir(CancellationToken iptal)
    {
        var yayinOnce = Random.Shared.Next(3) == 0;
        var trOnly = yz.Value.Deneme;
        var id = await db.Database.SqlQuery<Guid?>($"""
            UPDATE "Icerikler" SET "Durum" = 'Isleniyor', "SonrakiDeneme" = now() + interval '20 minutes', "DenemeSayisi" = "DenemeSayisi" + 1
            WHERE "Id" = (
                SELECT "Id" FROM "Icerikler"
                WHERE "Durum" IN ('Kuyrukta', 'Isleniyor') AND "SonrakiDeneme" <= now() AND (NOT {trOnly} OR "OzgunDil" = 'tr')
                ORDER BY "EkleyenId" IS NULL, ({yayinOnce} AND "Tur" IN ('AkademikCalisma', 'Dergi', 'Rapor')) DESC, "YayinTarihi" DESC NULLS LAST
                FOR UPDATE SKIP LOCKED LIMIT 1)
            RETURNING "Id" AS "Value"
            """).ToListAsync(iptal);
        return id.FirstOrDefault();
    }

    public async Task Isle(Guid id, CancellationToken iptal)
    {
        var i = await db.Icerikler.Include(x => x.Kaynak).Include(x => x.Branslar).Include(x => x.Etiketler).FirstAsync(x => x.Id == id, iptal);
        try
        {
            await Adimlar(i, iptal);
        }
        catch (YapayZekaHatasi h)
        {
            if (i.DenemeSayisi >= 2) Bitir(i, i.EkleyenId is null ? IcerikDurumu.Reddedildi : IcerikDurumu.OnayBekliyor, h.Message);
            else Ertele(i, h.Message, TimeSpan.FromMinutes(5));
        }
        catch (Exception h) when (!iptal.IsCancellationRequested && Gecici(h))
        {
            i.DenemeSayisi--;
            Ertele(i, "Yapay zeka hizmetine ulaşılamadı.", TimeSpan.FromMinutes(2));
            await db.SaveChangesAsync(iptal);
            throw new HizmetHatasi(Metin.Kes(h.Message, 300), h);
        }
        await db.SaveChangesAsync(iptal);
    }

    private static bool Gecici(Exception h) => h is HttpRequestException or TaskCanceledException or Anthropic.Exceptions.AnthropicException;

    private async Task Adimlar(Icerik i, CancellationToken iptal)
    {
        var ipucu = i.DurumNotu?.StartsWith("ipucu:") == true ? i.DurumNotu[6..] : null;

        // 3. Tam metin
        if (!await MetniAl(i, iptal)) return;
        var rapor = i.Tur == IcerikTuru.Rapor && !i.YalnizcaOzet && i.KaynakMetin!.Length > 12_000;
        var ham = new HamIcerik(i.OzgunBaslik, i.YayinciAdi ?? i.Kaynak.Ad, i.OzgunDil, i.Tur, i.KaynakMetin!,
            ipucu is null ? i.Kaynak.BransKodlari : [.. i.Kaynak.BransKodlari, ipucu], rapor);

        // 4. Sınıflandırma
        var branslar = await db.Branslar.Where(b => b.Etkin).OrderBy(b => b.Sira).ToListAsync(iptal);
        var s = await Kaydet(i, "Siniflandirma", () => yazar.Siniflandir(ham, branslar, iptal), iptal);
        if (!s.EgitimleIlgili && i.EkleyenId is null) { Bitir(i, IcerikDurumu.Reddedildi, "Öğretmenleri ilgilendiren bir içerik değil."); return; }
        Siniflandir(i, s, branslar);
        await Etiketle(i, s.Etiketler, iptal);
        if (i.Branslar.Count == 0 && i.EkleyenId is null) { Bitir(i, IcerikDurumu.Reddedildi, "Hiçbir branşla ilişkilendirilemedi."); return; }

        // 5. Yazım
        var y = await Kaydet(i, "Yazim", () => yazar.Yaz(ham, iptal), iptal);
        i.Baslik = Metin.Kes(y.Baslik.Trim(), 200);
        i.Ozet = y.Ozet.Trim();
        i.Ayrintilar = y.Ayrintilar.Select(a => a.Trim()).Where(a => a != "").Take(5).ToList();
        i.NedenOnemli = y.NedenOnemli.Trim();
        i.BolumOzetleri = rapor ? y.Bolumler.Where(b => b.Ozet.Trim() != "").ToList() : [];
        if (string.IsNullOrEmpty(i.YayimlayanKurum) && y.YayimlayanKurum.Trim() is { Length: > 0 } kurum) i.YayimlayanKurum = Metin.Kes(kurum, 200);
        AramaMetniniYaz(i);

        // 6. Kalite kapısı
        if (i.Baslik == "" || i.Ozet == "" || i.Ayrintilar.Count < 3 || i.NedenOnemli == "") { Sorunlu(i, "Yazım eksik: başlık, özet, en az üç ayrıntı ve önem cümlesi gerekir."); return; }
        var supheli = SayiDenetimi.Bulunamayanlar(string.Join('\n', [i.Baslik, i.Ozet, .. i.Ayrintilar, i.NedenOnemli, .. i.BolumOzetleri.Select(b => b.Ozet)]), i.OzgunBaslik + "\n" + i.KaynakMetin);
        var d = await Kaydet(i, "Denetim", () => yazar.Denetle(ham, y, supheli, iptal), iptal);
        if (!d.Uygun || d.Sorunlar.Count > 0) { Sorunlu(i, "Doğruluk denetimi: " + Metin.Kes(string.Join("; ", d.Sorunlar), 800)); return; }

        if (await ayarlar.Acik("gorselKullan") && i.GorselKaynakAdresi is not null) i.GorselDosyasi = await gorsel.Indir(i.Id, i.GorselKaynakAdresi, iptal);

        // 7. Yayın ya da onay kuyruğu
        var hassasSoz = (await ayarlar.Liste("hassasSozcukler")).FirstOrDefault(h => SozcukGecer(i.OzgunBaslik + " " + i.Baslik, h));
        i.Hassas = s.Hassas || hassasSoz is not null;
        var neden = i.Hassas ? "Hassas konu: " + (s.Hassas && s.HassasNeden != "" ? s.HassasNeden : $"başlıkta “{hassasSoz}” geçiyor")
            : i.EkleyenId is not null ? "Elle eklendi; yayımlamadan önce metni gözden geçirin."
            : i.Kaynak.Toplayici == ToplayiciTuru.Arama && !await OnayliYayinci(i, iptal) ? $"Onaylı kaynak listesinde olmayan yayıncı: {i.YayinciAdi}"
            : null;
        if (neden is null) Yayimla(i);
        else { i.OnayNedeni = Metin.Kes(neden, 500); Bitir(i, IcerikDurumu.OnayBekliyor, null); }
    }

    private async Task<bool> MetniAl(Icerik i, CancellationToken iptal)
    {
        var elle = i.EkleyenId is not null;
        var enAz = i.YalnizcaOzet ? 300 : 700;
        if (i.KaynakMetin is null || i.GorselKaynakAdresi is null && !i.YalnizcaOzet && !(elle && i.KaynakMetin is not null))
        {
            try
            {
                var sinir = await ayarlar.Tam("raporSayfaSiniri");
                using var zaman = CancellationTokenSource.CreateLinkedTokenSource(iptal);
                zaman.CancelAfter(TimeSpan.FromMinutes(2));
                var sayfa = await tamMetin.Oku(i.OzgunAdres, i.Tur == IcerikTuru.Rapor || elle, sinir, zaman.Token);
                if (sayfa.Metin.Length > (i.KaynakMetin?.Length ?? 0)) i.KaynakMetin = sayfa.Metin;
                i.GorselKaynakAdresi ??= sayfa.Gorsel;
                i.PdfAdresi ??= sayfa.Pdf;
                i.SayfaSayisi ??= sayfa.SayfaSayisi;
                i.YayinTarihi ??= sayfa.Tarih;
                if (elle)
                {
                    if (i.OzgunBaslik == i.OzgunAdres && sayfa.Baslik is not null) i.OzgunBaslik = Metin.Kes(Metin.Duz(sayfa.Baslik), 400);
                    if (sayfa.Dil is { Length: 2 }) i.OzgunDil = sayfa.Dil;
                }
                i.MetinKesildi = sayfa.Kesildi;
            }
            catch (Exception h) when (!iptal.IsCancellationRequested && i.KaynakMetin is null)
            {
                var kalici = h is HttpRequestException { StatusCode: HttpStatusCode.Forbidden or HttpStatusCode.NotFound or HttpStatusCode.Gone or HttpStatusCode.Unauthorized or HttpStatusCode.PaymentRequired };
                var mesaj = "Tam metin alınamadı: " + Metin.Kes(h is OperationCanceledException ? "kaynak zamanında yanıt vermedi" : h.Message, 200);
                Yaz(i, "TamMetin", false, mesaj);
                if (kalici || i.DenemeSayisi >= AzamiDeneme) Bitir(i, IcerikDurumu.Reddedildi, mesaj); else Ertele(i, mesaj, TimeSpan.FromMinutes(20 * i.DenemeSayisi));
                return false;
            }
            catch (Exception) when (!iptal.IsCancellationRequested) { /* akıştaki tam metin yeterli, yalnızca görsel alınamadı */ }
        }
        // Yayın tarihi yalnızca sayfada yazan içeriklerde eskilik burada anlaşılır.
        if (!elle && i.YayinTarihi < DateTime.UtcNow.AddDays(-await ayarlar.Tam("yayinGunSiniri"))) { Bitir(i, IcerikDurumu.Reddedildi, "Yayın tarihi eski."); return false; }
        if ((i.KaynakMetin?.Length ?? 0) < enAz)
        {
            var mesaj = "Tam metin alınamadı: sayfada yeterli metin yok.";
            Yaz(i, "TamMetin", false, mesaj);
            Bitir(i, IcerikDurumu.Reddedildi, mesaj);
            return false;
        }
        Yaz(i, "TamMetin", true, $"{i.KaynakMetin!.Length} karakter");
        return true;
    }

    private static void Siniflandir(Icerik i, Siniflandirma s, List<Brans> branslar)
    {
        // Akademik çalışma, dergi, rapor ve ekip içeriğinde kaynağın türü esastır; haber ile makaleyi metin ayırır.
        if (i.Tur is IcerikTuru.Haber or IcerikTuru.Makale)
            i.Tur = s.Tur switch { "makale" => IcerikTuru.Makale, "haber" => IcerikTuru.Haber, _ => i.Tur };
        if (s.Dil is { Length: 2 }) i.OzgunDil = s.Dil.ToLowerInvariant();
        var bolum = s.YapayZekaIlgili ? Bolum.YapayZeka : Bolum.Alan;
        i.Branslar.Clear();
        foreach (var b in branslar)
        {
            var puan = s.Branslar.Where(x => x.Kod == b.Kod).Select(x => Math.Clamp(x.Puan, 0, 100)).DefaultIfEmpty(0).Max();
            if (puan >= 50) i.Branslar.Add(new IcerikBrans { Brans = b, BransId = b.Id, IlgiPuani = puan, Bolum = bolum });
            else if (s.Genel) i.Branslar.Add(new IcerikBrans { Brans = b, BransId = b.Id, IlgiPuani = 30, Bolum = bolum });
        }
    }

    public async Task Etiketle(Icerik i, IEnumerable<string> adlar, CancellationToken iptal)
    {
        var temiz = adlar.Select(a => a.Trim().ToLower(Metin.Turkce)).Where(a => a.Length is > 1 and <= 40).DistinctBy(Metin.Slug).Take(6).ToDictionary(Metin.Slug, a => a);
        foreach (var (anahtar, ad) in temiz)   // eşzamanlı işleyiciler aynı etiketi ekleyebilir
            await db.Database.ExecuteSqlAsync($"""INSERT INTO "Etiketler" ("Ad", "Anahtar") VALUES ({ad}, {anahtar}) ON CONFLICT ("Anahtar") DO NOTHING""", iptal);
        var etiketler = await db.Etiketler.Where(e => temiz.Keys.Contains(e.Anahtar)).ToListAsync(iptal);
        i.Etiketler.Clear();
        i.Etiketler.AddRange(etiketler);
    }

    public static void AramaMetniniYaz(Icerik i) =>
        i.AramaMetni = Metin.Sade(string.Join(' ', [i.Baslik, i.Ozet, .. i.Etiketler.Select(e => e.Ad)]));

    public static void Yayimla(Icerik i)
    {
        i.Durum = IcerikDurumu.Yayinda;
        i.YayinaAlinma ??= DateTime.UtcNow;
        i.DurumNotu = null;
        i.OnayNedeni = null;
    }

    public static bool SozcukGecer(string metin, string sozcuk)
    {
        var m = " " + System.Text.RegularExpressions.Regex.Replace(Metin.Sade(metin), "[^a-z0-9]+", " ") + " ";
        var s = System.Text.RegularExpressions.Regex.Replace(Metin.Sade(sozcuk), "[^a-z0-9]+", " ").Trim();
        // Kısa sözcükler (chp, grev) tam, uzunlar ek alabildiği için önek olarak aranır.
        return s != "" && m.Contains(s.Length <= 5 ? $" {s} " : $" {s}");
    }

    private async Task<bool> OnayliYayinci(Icerik i, CancellationToken iptal)
    {
        var sunucu = new Uri(i.OzgunAdres).Host.Replace("www.", "");
        var adresler = await db.Kaynaklar.Where(k => k.Onayli && k.Toplayici == ToplayiciTuru.Rss && k.Adres.Contains(sunucu)).Select(k => k.Adres).ToListAsync(iptal);
        return adresler.Any(a => new Uri(a).Host.Replace("www.", "") == sunucu);
    }

    private static void Sorunlu(Icerik i, string mesaj)
    {
        // Elle eklenen içerik silinmez, ekip düzeltebilsin diye onay kuyruğuna düşer.
        if (i.EkleyenId is null) { Bitir(i, IcerikDurumu.Reddedildi, mesaj); return; }
        i.OnayNedeni = mesaj;
        Bitir(i, IcerikDurumu.OnayBekliyor, null);
    }

    private static void Bitir(Icerik i, IcerikDurumu durum, string? not) { i.Durum = durum; i.DurumNotu = not; }

    private static void Ertele(Icerik i, string not, TimeSpan sure)
    {
        i.Durum = IcerikDurumu.Kuyrukta;
        if (i.DurumNotu?.StartsWith("ipucu:") != true) i.DurumNotu = not;
        i.SonrakiDeneme = DateTime.UtcNow + sure;
    }

    private void Yaz(Icerik i, string adim, bool basarili, string sonuc) =>
        db.IslemKayitlari.Add(new IslemKaydi { Adim = adim, IcerikId = i.Id, KaynakId = i.KaynakId, Basarili = basarili, Sonuc = Metin.Kes(sonuc, 900) });

    private async Task<T> Kaydet<T>(Icerik i, string adim, Func<Task<YzSonuc<T>>> cagri, CancellationToken iptal)
    {
        try
        {
            var r = await cagri();
            i.Yazan = r.Model;
            db.IslemKayitlari.Add(new IslemKaydi
            {
                Adim = adim, IcerikId = i.Id, KaynakId = i.KaynakId, Basarili = true, Model = r.Model, SureMs = r.SureMs,
                GirdiToken = r.GirdiToken, CiktiToken = r.CiktiToken, MaliyetUsd = r.MaliyetUsd,
            });
            await db.SaveChangesAsync(iptal);   // maliyet, sonraki adım başarısız olsa da kayda geçer
            return r.Deger;
        }
        catch (Exception h) when (!iptal.IsCancellationRequested && (h is YapayZekaHatasi || Gecici(h)))
        {
            Yaz(i, adim, false, h.Message);
            throw;
        }
    }
}
