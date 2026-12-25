using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OgretmenGundemi.Hat;
using OgretmenGundemi.Hat.YapayZeka;
using OgretmenGundemi.Hesap;
using OgretmenGundemi.Ortak;
using OgretmenGundemi.Veri;
using System.Security.Claims;

namespace OgretmenGundemi.Yonetim;

public record BransSecimi(string Kod, int IlgiPuani, Bolum Bolum);
public record IcerikDuzeltme(string? Baslik, string? Ozet, string[]? Ayrintilar, string? NedenOnemli, IcerikTuru Tur, string[]? Etiketler, BransSecimi[]? Branslar);
public record DurumIstegi(string? Islem);
public record OneCikarIstegi(bool Acik, string? Brans);
public record KaynakIstegi(string? Ad, string? Adres, IcerikTuru Tur, ToplayiciTuru Toplayici, string? Dil, string? Ulke, int TaramaSaat, bool Etkin, bool GenelYayin, string[]? Branslar, string? BaglantiDeseni, string? Notu);
public record BransIstegi(string? Ad, string[]? AnahtarSozcukler, string? SorguTr, string? SorguEn, bool Etkin);
public record BildirimKapatma(BildirimDurumu Durum);
public record AyarIstegi(string? Deger);

public class GunSatiri
{
    public DateOnly Gun { get; set; }
    public int Toplanan { get; set; }
    public int Yayimlanan { get; set; }
    public int Hata { get; set; }
    public int EtkinKullanici { get; set; }
    public int AcilanIcerik { get; set; }
    public int IndirilenSunum { get; set; }
    public decimal MaliyetUsd { get; set; }
}

public static class YonetimUclari
{
    private const int SayfaBoyu = 30, PdfSiniri = 40_000_000;

    public static void Esle(RouteGroupBuilder api)
    {
        var g = api.MapGroup("/yonetim").RequireAuthorization(Oturum.YonetimIlkesi);
        Ozet(g);
        Icerikler(g);
        Kaynaklar(g);
        Branslar(g);
        Bildirimler(g);

        g.MapGet("/ayarlar", (AyarServisi ayar) => ayar.Tumu());
        g.MapPut("/ayarlar/{anahtar}", async (string anahtar, AyarIstegi i, AyarServisi ayar) =>
            await ayar.Yaz(anahtar, i.Deger ?? "") is { } hata ? HesapUclari.Sorun(hata) : Results.NoContent());
    }

    private static void Ozet(RouteGroupBuilder g)
    {
        g.MapGet("/ozet", async (UygulamaDb db, AyarServisi ayar, IOptions<YapayZekaAyari> yz) =>
        {
            var bugun = Zaman.Bugun();
            var bas = bugun.AddDays(-13);
            var gunler = await db.Database.SqlQuery<GunSatiri>($"""
                WITH g AS (SELECT d::date AS gun FROM generate_series({bas}::date, {bugun}::date, interval '1 day') d)
                SELECT g.gun AS "Gun",
                  (SELECT count(*)::int FROM "Icerikler" i WHERE i."EklenmeTarihi" >= g.gun::timestamp AT TIME ZONE 'Europe/Istanbul' AND i."EklenmeTarihi" < (g.gun + 1)::timestamp AT TIME ZONE 'Europe/Istanbul') AS "Toplanan",
                  (SELECT count(*)::int FROM "Icerikler" i WHERE i."YayinaAlinma" >= g.gun::timestamp AT TIME ZONE 'Europe/Istanbul' AND i."YayinaAlinma" < (g.gun + 1)::timestamp AT TIME ZONE 'Europe/Istanbul') AS "Yayimlanan",
                  (SELECT count(*)::int FROM "IslemKayitlari" k WHERE NOT k."Basarili" AND k."Tarih" >= g.gun::timestamp AT TIME ZONE 'Europe/Istanbul' AND k."Tarih" < (g.gun + 1)::timestamp AT TIME ZONE 'Europe/Istanbul') AS "Hata",
                  (SELECT count(*)::int FROM "GunlukEtkinlikler" e WHERE e."Gun" = g.gun) AS "EtkinKullanici",
                  (SELECT coalesce(sum(e."AcilanIcerik"), 0)::int FROM "GunlukEtkinlikler" e WHERE e."Gun" = g.gun) AS "AcilanIcerik",
                  (SELECT count(*)::int FROM "SunumIndirmeleri" s WHERE s."Tarih" >= g.gun::timestamp AT TIME ZONE 'Europe/Istanbul' AND s."Tarih" < (g.gun + 1)::timestamp AT TIME ZONE 'Europe/Istanbul') AS "IndirilenSunum",
                  (SELECT coalesce(sum(k."MaliyetUsd"), 0) FROM "IslemKayitlari" k WHERE k."Tarih" >= g.gun::timestamp AT TIME ZONE 'Europe/Istanbul' AND k."Tarih" < (g.gun + 1)::timestamp AT TIME ZONE 'Europe/Istanbul') AS "MaliyetUsd"
                FROM g
                """).ToListAsync();
            var durumlar = await db.Icerikler.GroupBy(i => i.Durum).Select(x => new { x.Key, N = x.Count() }).ToDictionaryAsync(x => x.Key.ToString(), x => x.N);
            var kurulus = DateTime.UtcNow.AddDays(-30);
            return new
            {
                Gunler = gunler.OrderByDescending(x => x.Gun),
                Durumlar = durumlar,
                AcikBildirim = await db.HataBildirimleri.CountAsync(h => h.Durum == BildirimDurumu.Acik),
                HataliKaynak = await db.Kaynaklar.CountAsync(k => k.Etkin && k.HataSayisi > 0),
                Kullanici = await db.Kullanicilar.CountAsync(k => k.DogrulamaTarihi != null),
                AylikEtkin = await db.GunlukEtkinlikler.Where(e => e.Gun > bugun.AddDays(-30)).Select(e => e.KullaniciId).Distinct().CountAsync(),
                AylikMaliyetUsd = await db.IslemKayitlari.Where(k => k.Tarih > kurulus).SumAsync(k => k.MaliyetUsd),
                GunlukSinirUsd = await ayar.Sayi("gunlukYzSiniriUsd"),
                YapayZeka = new { yz.Value.Saglayici, yz.Value.Deneme, Uyari = yz.Value.Eksik() },
            };
        });

        g.MapGet("/kayitlar", async (string? adim, bool? hatali, int? atla, UygulamaDb db) =>
        {
            var s = db.IslemKayitlari.AsNoTracking().Where(k => (adim == null || k.Adim == adim) && (hatali != true || !k.Basarili));
            return await s.OrderByDescending(k => k.Id).Skip(Math.Max(0, atla ?? 0)).Take(100).Select(k => new
            {
                k.Id, k.Tarih, k.Adim, k.Basarili, k.Sonuc, k.Model, k.GirdiToken, k.CiktiToken, k.MaliyetUsd, k.SureMs, k.IcerikId,
                Kaynak = db.Kaynaklar.Where(x => x.Id == k.KaynakId).Select(x => x.Ad).FirstOrDefault(),
                Icerik = db.Icerikler.Where(x => x.Id == k.IcerikId).Select(x => x.Baslik ?? x.OzgunBaslik).FirstOrDefault(),
            }).ToListAsync();
        });
    }

    private static void Icerikler(RouteGroupBuilder g)
    {
        g.MapGet("/icerikler", async (IcerikDurumu? durum, string? q, int? atla, UygulamaDb db) =>
        {
            var s = db.Icerikler.AsNoTracking().Where(i => durum == null || i.Durum == durum);
            if (!string.IsNullOrWhiteSpace(q))
            {
                var kalip = "%" + q.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
                var sade = "%" + Metin.Sade(q.Trim()).Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
                s = s.Where(i => EF.Functions.ILike(i.OzgunBaslik, kalip) || EF.Functions.Like(i.AramaMetni, sade));
            }
            var toplam = await s.CountAsync();
            var bas = Math.Max(0, atla ?? 0);
            var liste = await s.OrderByDescending(i => i.YayinaAlinma ?? i.EklenmeTarihi).Skip(bas).Take(SayfaBoyu).Select(i => new
            {
                i.Id, Baslik = i.Baslik ?? i.OzgunBaslik, i.OzgunBaslik, i.OzgunAdres, Kaynak = i.YayinciAdi ?? i.Kaynak.Ad, Tur = i.Tur.ToString(), Durum = i.Durum.ToString(),
                i.DurumNotu, i.OnayNedeni, i.Hassas, i.EklenmeTarihi, i.YayinaAlinma, i.Ozet, Elle = i.EkleyenId != null, OneCikan = i.Branslar.Any(b => b.OneCikarilma != null),
                Branslar = i.Branslar.Where(b => b.IlgiPuani >= 50).OrderByDescending(b => b.IlgiPuani).Select(b => b.Brans.Ad).ToList(),
            }).ToListAsync();
            return new { Toplam = toplam, Icerikler = liste };
        });

        g.MapGet("/icerikler/{id:guid}", async (Guid id, UygulamaDb db) =>
        {
            var i = await db.Icerikler.AsNoTracking().Where(x => x.Id == id).Select(x => new
            {
                x.Id, x.Baslik, x.Ozet, x.Ayrintilar, x.NedenOnemli, x.BolumOzetleri, Tur = x.Tur.ToString(), Durum = x.Durum.ToString(), x.DurumNotu, x.OnayNedeni, x.Hassas,
                x.OzgunBaslik, x.OzgunAdres, x.OzgunDil, Kaynak = x.YayinciAdi ?? x.Kaynak.Ad, x.YayinTarihi, x.Yazan, x.KaynakMetin, Gorsel = x.GorselDosyasi != null,
                Etiketler = x.Etiketler.Select(e => e.Ad).ToList(),
                Branslar = x.Branslar.OrderByDescending(b => b.IlgiPuani).ThenBy(b => b.Brans.Sira).Select(b => new { b.Brans.Kod, b.Brans.Ad, b.IlgiPuani, Bolum = b.Bolum.ToString(), b.OneCikarilma }).ToList(),
            }).FirstOrDefaultAsync();
            return i is null ? Results.NotFound() : Results.Ok(i);
        });

        g.MapPut("/icerikler/{id:guid}", async (Guid id, IcerikDuzeltme d, UygulamaDb db, Isleyici isleyici, CancellationToken iptal) =>
        {
            var i = await db.Icerikler.Include(x => x.Branslar).ThenInclude(x => x.Brans).Include(x => x.Etiketler).FirstOrDefaultAsync(x => x.Id == id, iptal);
            if (i is null) return Results.NotFound();
            var hata = new Dictionary<string, string[]>();
            var ayrinti = (d.Ayrintilar ?? []).Select(a => a.Trim()).Where(a => a != "").ToList();
            if (d.Baslik?.Trim().Length is not (>= 5 and <= 200)) hata["baslik"] = ["Başlık 5 ile 200 karakter arasında olmalı."];
            if (d.Ozet?.Trim().Length is not (>= 20 and <= 2000)) hata["ozet"] = ["Özet 20 ile 2.000 karakter arasında olmalı."];
            if (ayrinti.Count is < 3 or > 5) hata["ayrintilar"] = ["3 ile 5 arasında ayrıntı maddesi yazın."];
            if (string.IsNullOrWhiteSpace(d.NedenOnemli)) hata["nedenOnemli"] = ["Bu alan boş bırakılamaz."];
            var secim = (d.Branslar ?? []).DistinctBy(b => b.Kod).ToDictionary(b => b.Kod);
            var branslar = await db.Branslar.Where(b => secim.Keys.Contains(b.Kod)).ToListAsync(iptal);
            if (branslar.Count == 0) hata["branslar"] = ["En az bir branş seçin."];
            if (hata.Count > 0) return Results.ValidationProblem(hata);

            i.Baslik = d.Baslik!.Trim();
            i.Ozet = d.Ozet!.Trim();
            i.Ayrintilar = ayrinti;
            i.NedenOnemli = d.NedenOnemli!.Trim();
            i.Tur = d.Tur;
            i.Branslar.RemoveAll(b => !secim.ContainsKey(b.Brans.Kod));
            foreach (var b in branslar)
            {
                var s = secim[b.Kod];
                var var = i.Branslar.FirstOrDefault(x => x.BransId == b.Id);
                if (var is null) i.Branslar.Add(var = new IcerikBrans { BransId = b.Id });
                var.IlgiPuani = Math.Clamp(s.IlgiPuani, 0, 100);
                var.Bolum = s.Bolum;
            }
            await isleyici.Etiketle(i, d.Etiketler ?? [], iptal);
            Isleyici.AramaMetniniYaz(i);
            Yaz(db, i.Id, "İçerik düzeltildi");
            await db.SaveChangesAsync(iptal);
            if (i.Durum == IcerikDurumu.Yayinda) await SunumlariYenile(db, id);
            return Results.NoContent();
        });

        // YNT-3 ve YNT-7: yayımla, kaldır, reddet, yeniden işle.
        g.MapPost("/icerikler/{id:guid}/durum", async (Guid id, DurumIstegi d, UygulamaDb db) =>
        {
            var i = await db.Icerikler.Include(x => x.Branslar).FirstOrDefaultAsync(x => x.Id == id);
            if (i is null) return Results.NotFound();
            switch (d.Islem)
            {
                case "yayimla":
                    if (i.Baslik is null or "" || i.Ozet is null or "" || i.NedenOnemli is null or "" || i.Ayrintilar.Count < 3 || i.Branslar.Count == 0)
                        return HesapUclari.Sorun("İçeriğin metni ya da branşı eksik. Önce düzenleyip eksikleri tamamlayın.");
                    Isleyici.Yayimla(i);
                    break;
                case "kaldir": i.Durum = IcerikDurumu.Kaldirildi; i.DurumNotu = "Yönetici kaldırdı."; break;
                case "reddet": i.Durum = IcerikDurumu.Reddedildi; i.DurumNotu = "Yönetici reddetti."; break;
                case "yeniden-isle":
                    if (i.Durum is IcerikDurumu.Yayinda) return HesapUclari.Sorun("Yayındaki içeriği önce kaldırın.");
                    i.Durum = IcerikDurumu.Kuyrukta; i.DurumNotu = null; i.OnayNedeni = null; i.DenemeSayisi = 0; i.SonrakiDeneme = DateTime.UtcNow;
                    break;
                default: return HesapUclari.Sorun("Bilinmeyen işlem.");
            }
            Yaz(db, id, "Yönetici işlemi: " + d.Islem);
            await db.SaveChangesAsync();
            if (d.Islem is "yayimla" or "kaldir") await SunumlariYenile(db, id);
            return Results.NoContent();
        });

        g.MapPost("/icerikler/{id:guid}/one-cikar", async (Guid id, OneCikarIstegi d, UygulamaDb db) =>
        {
            DateTime? an = d.Acik ? DateTime.UtcNow : null;
            var n = await db.IcerikBranslari.Where(x => x.IcerikId == id && x.Icerik.Durum == IcerikDurumu.Yayinda && (d.Brans == null || x.Brans.Kod == d.Brans))
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.OneCikarilma, an));
            return n > 0 ? Results.NoContent() : Results.NotFound();
        });

        // YNT-4: bağlantı ya da PDF ile elle ekleme. İçerik aynı hattan geçer, sonunda onay kuyruğuna düşer.
        g.MapPost("/icerikler", async (HttpRequest istek, ClaimsPrincipal p, UygulamaDb db, IDosyaDeposu depo, AyarServisi ayar, IConfiguration yapi, CancellationToken iptal) =>
        {
            var form = await istek.ReadFormAsync(iptal);
            string Al(string ad) => form[ad].ToString().Trim();
            var adres = Al("adres");
            var dosya = form.Files.GetFile("pdf");
            if (!Enum.TryParse<IcerikTuru>(Al("tur"), true, out var tur)) return HesapUclari.Sorun("İçerik türünü seçin.");
            if (adres == "" && dosya is null) return HesapUclari.Sorun("Bir bağlantı yazın ya da PDF seçin.");
            if (adres != "" && !(Uri.TryCreate(adres, UriKind.Absolute, out var u) && u.Scheme is "http" or "https")) return HesapUclari.Sorun("Bağlantı http:// ya da https:// ile başlamalı.");
            var kaynak = await db.Kaynaklar.FirstAsync(k => k.Toplayici == ToplayiciTuru.Elle, iptal);
            var id = Guid.CreateVersion7();
            SayfaIcerigi? pdf = null;
            if (dosya is not null)
            {
                if (dosya.Length > PdfSiniri) return HesapUclari.Sorun("PDF en fazla 40 MB olabilir.");
                using var bellek = new MemoryStream();
                await dosya.CopyToAsync(bellek, iptal);
                var veri = bellek.ToArray();
                if (!veri.AsSpan().StartsWith("%PDF"u8)) return HesapUclari.Sorun("Dosya geçerli bir PDF değil.");
                try { pdf = TamMetin.Pdf(veri, await ayar.Tam("raporSayfaSiniri")); }
                catch (Exception) { return HesapUclari.Sorun("PDF okunamadı. Dosya şifreli ya da bozuk olabilir."); }
                if (pdf.Metin.Length < 700) return HesapUclari.Sorun("PDF'te okunabilir metin bulunamadı. Taranmış görüntü olabilir.");
                await depo.Yaz($"pdf/{id:N}.pdf", veri, "application/pdf", iptal);
                if (adres == "") adres = $"{(yapi["Site:Adres"] ?? "").TrimEnd('/')}/api/icerik/{id}/pdf";
            }
            var baslik = Al("baslik") is { Length: > 0 } b ? b : pdf?.Baslik ?? (dosya is null ? adres : Path.GetFileNameWithoutExtension(dosya.FileName));
            var i = new Icerik
            {
                Id = id, KaynakId = kaynak.Id, OzgunAdres = adres, AdresAnahtari = Metin.AdresAnahtari(adres), OzgunBaslik = Metin.Kes(baslik, 400), BaslikAnahtari = Metin.BaslikAnahtari(baslik),
                OzgunDil = "tr", Tur = tur, EkleyenId = p.Id(), KaynakMetin = pdf?.Metin, SayfaSayisi = pdf?.SayfaSayisi, MetinKesildi = pdf?.Kesildi ?? false,
                PdfAdresi = pdf is null ? null : $"{(yapi["Site:Adres"] ?? "").TrimEnd('/')}/api/icerik/{id}/pdf",
                YayinciAdi = Al("yayinci") is { Length: > 0 } y ? Metin.Kes(y, 200) : dosya is null ? new Uri(adres).Host.Replace("www.", "") : null,
                YayinTarihi = DateOnly.TryParse(Al("tarih"), System.Globalization.CultureInfo.InvariantCulture, out var t) ? Zaman.GunBasi(t) : null,
            };
            if (await db.Icerikler.Where(x => x.AdresAnahtari == i.AdresAnahtari).Select(x => new { x.Id }).FirstOrDefaultAsync(iptal) is not null)
                return HesapUclari.Sorun("Bu bağlantı daha önce eklenmiş. İçerikler sayfasında arayabilirsiniz.", 409);
            db.Icerikler.Add(i);
            await db.SaveChangesAsync(iptal);
            return Results.Accepted(null as string, new { i.Id });
        }).DisableAntiforgery().WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(PdfSiniri + 1_000_000));
    }

    private static void Kaynaklar(RouteGroupBuilder g)
    {
        g.MapGet("/kaynaklar", async (UygulamaDb db) =>
        {
            var esik = DateTime.UtcNow.AddDays(-7);
            return await db.Kaynaklar.AsNoTracking().Where(k => k.Toplayici != ToplayiciTuru.Elle).OrderBy(k => k.Ad).Select(k => new
            {
                k.Id, k.Ad, k.Adres, Tur = k.Tur.ToString(), Toplayici = k.Toplayici.ToString(), k.Dil, k.Ulke, k.TaramaSaat, k.SonTarama, k.SonrakiTarama, k.SonIcerik, k.HataSayisi, k.SonHata,
                k.Etkin, k.GenelYayin, Branslar = k.BransKodlari, k.BaglantiDeseni, k.Koken, k.Notu,
                Yayimlanan = db.Icerikler.Count(i => i.KaynakId == k.Id && i.Durum == IcerikDurumu.Yayinda && i.YayinaAlinma > esik),
            }).ToListAsync();
        });

        g.MapPost("/kaynaklar", async (KaynakIstegi i, UygulamaDb db) =>
        {
            if (KaynakHatasi(i) is { } h) return h;
            var adres = i.Adres!.Trim();
            if (await db.Kaynaklar.AnyAsync(k => k.Adres == adres)) return Results.ValidationProblem(new Dictionary<string, string[]> { ["adres"] = ["Bu adres zaten kayıtlı."] });
            var k = new Kaynak { Ad = "", Adres = "", Koken = "Panel" };
            KaynakYaz(k, i);
            db.Kaynaklar.Add(k);
            await db.SaveChangesAsync();
            return Results.Created(null as string, new { k.Id });
        });

        g.MapPut("/kaynaklar/{id:int}", async (int id, KaynakIstegi i, UygulamaDb db) =>
        {
            if (KaynakHatasi(i) is { } h) return h;
            var k = await db.Kaynaklar.FirstOrDefaultAsync(x => x.Id == id && x.Toplayici != ToplayiciTuru.Elle);
            if (k is null) return Results.NotFound();
            var adres = i.Adres!.Trim();
            if (await db.Kaynaklar.AnyAsync(x => x.Adres == adres && x.Id != id)) return Results.ValidationProblem(new Dictionary<string, string[]> { ["adres"] = ["Bu adres başka bir kaynakta kayıtlı."] });
            if (k.Adres != adres || !k.Etkin && i.Etkin) { k.SonrakiTarama = null; k.HataSayisi = 0; k.SonHata = null; }
            KaynakYaz(k, i);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        g.MapPost("/kaynaklar/{id:int}/tara", async (int id, UygulamaDb db) =>
            await db.Kaynaklar.Where(k => k.Id == id && k.Etkin && k.Toplayici != ToplayiciTuru.Elle).ExecuteUpdateAsync(s => s.SetProperty(k => k.SonrakiTarama, (DateTime?)null)) > 0
                ? Results.Accepted() : Results.NotFound());

        // Kaydetmeden önce kaynağın okunup okunmadığını gösterir.
        g.MapPost("/kaynaklar/dene", async (KaynakIstegi i, UygulamaDb db, Toplayici toplayici, CancellationToken iptal) =>
        {
            if (KaynakHatasi(i with { Ad = "deneme" }) is { } h) return h;
            var k = new Kaynak { Ad = "", Adres = "" };
            KaynakYaz(k, i);
            try
            {
                using var zaman = CancellationTokenSource.CreateLinkedTokenSource(iptal);
                zaman.CancelAfter(TimeSpan.FromSeconds(30));
                var branslar = await db.Branslar.AsNoTracking().Where(b => b.Etkin).OrderBy(b => b.Sira).Take(2).ToListAsync(iptal);
                var bulunan = await toplayici.Topla(k, branslar, zaman.Token);
                return Results.Ok(new { Sayi = bulunan.Count, Ornekler = bulunan.Take(5).Select(a => new { a.Baslik, a.Adres, a.Tarih }) });
            }
            catch (Exception x) when (!iptal.IsCancellationRequested)
            {
                return HesapUclari.Sorun("Kaynak okunamadı: " + Metin.Kes(x is OperationCanceledException ? "zamanında yanıt vermedi." : x.Message, 200));
            }
        });
    }

    private static IResult? KaynakHatasi(KaynakIstegi i)
    {
        var hata = new Dictionary<string, string[]>();
        if (i.Ad?.Trim().Length is not (>= 2 and <= 200)) hata["ad"] = ["Kaynağın adını yazın."];
        if (!(Uri.TryCreate(i.Adres?.Trim(), UriKind.Absolute, out var u) && u.Scheme is "http" or "https")) hata["adres"] = ["http:// ya da https:// ile başlayan adresi yazın."];
        if (i.Toplayici == ToplayiciTuru.Elle) hata["toplayici"] = ["Toplama yöntemini seçin."];
        if (i.TaramaSaat is < 1 or > 168) hata["taramaSaat"] = ["Tarama sıklığı 1 ile 168 saat arasında olmalı."];
        if (!string.IsNullOrEmpty(i.BaglantiDeseni))
            try { _ = new Regex(i.BaglantiDeseni); } catch (ArgumentException) { hata["baglantiDeseni"] = ["Desen geçerli bir düzenli ifade değil."]; }
        return hata.Count > 0 ? Results.ValidationProblem(hata) : null;
    }

    private static void KaynakYaz(Kaynak k, KaynakIstegi i)
    {
        k.Ad = i.Ad?.Trim() ?? "";
        k.Adres = i.Adres!.Trim();
        k.Tur = i.Tur;
        k.Toplayici = i.Toplayici;
        k.Dil = i.Dil?.Trim().ToLowerInvariant() is { Length: 2 } d ? d : "en";
        k.Ulke = i.Ulke?.Trim() ?? "";
        k.TaramaSaat = i.TaramaSaat;
        k.Etkin = i.Etkin;
        k.GenelYayin = i.GenelYayin;
        k.BransKodlari = [.. i.Branslar ?? []];
        k.BaglantiDeseni = string.IsNullOrWhiteSpace(i.BaglantiDeseni) ? null : i.BaglantiDeseni.Trim();
        k.Notu = string.IsNullOrWhiteSpace(i.Notu) ? null : i.Notu.Trim();
    }

    private static void Branslar(RouteGroupBuilder g)
    {
        g.MapGet("/branslar", async (UygulamaDb db) =>
        {
            var esik = DateTime.UtcNow.AddDays(-7);
            return await db.Branslar.AsNoTracking().OrderBy(b => b.Sira).Select(b => new
            {
                b.Kod, b.Ad, b.AnahtarSozcukler, b.SorguTr, b.SorguEn, b.Etkin,
                Ogretmen = db.KullaniciBranslari.Count(k => k.BransId == b.Id),
                Alan = db.IcerikBranslari.Count(x => x.BransId == b.Id && x.IlgiPuani >= 50 && x.Bolum == Bolum.Alan && x.Icerik.Durum == IcerikDurumu.Yayinda && x.Icerik.YayinaAlinma > esik),
                YapayZeka = db.IcerikBranslari.Count(x => x.BransId == b.Id && x.IlgiPuani >= 50 && x.Bolum == Bolum.YapayZeka && x.Icerik.Durum == IcerikDurumu.Yayinda && x.Icerik.YayinaAlinma > esik),
            }).ToListAsync();
        });

        g.MapPut("/branslar/{kod}", async (string kod, BransIstegi i, UygulamaDb db) =>
        {
            var b = await db.Branslar.FirstOrDefaultAsync(x => x.Kod == kod);
            if (b is null) return Results.NotFound();
            var sozcukler = (i.AnahtarSozcukler ?? []).Select(s => s.Trim()).Where(s => s.Length > 1).Distinct().ToList();
            var hata = new Dictionary<string, string[]>();
            if (string.IsNullOrWhiteSpace(i.Ad)) hata["ad"] = ["Branşın adını yazın."];
            if (sozcukler.Count == 0) hata["anahtarSozcukler"] = ["En az bir anahtar sözcük yazın."];
            if (hata.Count > 0) return Results.ValidationProblem(hata);
            b.Ad = i.Ad!.Trim();
            b.AnahtarSozcukler = sozcukler;
            b.SorguTr = i.SorguTr?.Trim() ?? "";
            b.SorguEn = i.SorguEn?.Trim() ?? "";
            b.Etkin = i.Etkin;
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }

    private static void Bildirimler(RouteGroupBuilder g)
    {
        // Bildiren öğretmenin kimliği gösterilmez; sorunu çözmek için gerekmez.
        g.MapGet("/bildirimler", (BildirimDurumu? durum, UygulamaDb db) => db.HataBildirimleri.AsNoTracking().Where(h => h.Durum == (durum ?? BildirimDurumu.Acik))
            .OrderByDescending(h => h.Tarih).Take(200).Select(h => new
            {
                h.Id, h.Aciklama, h.Tarih, h.KapanmaTarihi, Durum = h.Durum.ToString(),
                Icerik = new { h.Icerik.Id, h.Icerik.Baslik, h.Icerik.OzgunAdres, Durum = h.Icerik.Durum.ToString(), Kaynak = h.Icerik.YayinciAdi ?? h.Icerik.Kaynak.Ad },
            }).ToListAsync());

        g.MapPost("/bildirimler/{id:int}/kapat", async (int id, BildirimKapatma i, UygulamaDb db) =>
        {
            if (i.Durum == BildirimDurumu.Acik) return HesapUclari.Sorun("Çözüldü ya da reddedildi olarak işaretleyin.");
            var n = await db.HataBildirimleri.Where(h => h.Id == id && h.Durum == BildirimDurumu.Acik)
                .ExecuteUpdateAsync(s => s.SetProperty(h => h.Durum, i.Durum).SetProperty(h => h.KapanmaTarihi, DateTime.UtcNow));
            return n > 0 ? Results.NoContent() : Results.NotFound();
        });
    }

    /// <summary>Düzeltilen ya da kaldırılan içeriğin geçtiği hazır sunumlar yeniden üretilir; eski PDF'te hatalı bilgi kalmaz.</summary>
    private static Task SunumlariYenile(UygulamaDb db, Guid icerikId) =>
        db.Sunumlar.Where(s => s.SahibiId == null && s.Durum != SunumDurumu.Hazirlaniyor && s.Icerikler.Any(x => x.IcerikId == icerikId))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Durum, SunumDurumu.Hazirlaniyor).SetProperty(x => x.DenemeSayisi, 0));

    private static void Yaz(UygulamaDb db, Guid id, string sonuc) =>
        db.IslemKayitlari.Add(new IslemKaydi { Adim = "Yonetim", IcerikId = id, Basarili = true, Sonuc = sonuc });
}
