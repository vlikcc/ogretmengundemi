using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using OgretmenGundemi.Hat;
using OgretmenGundemi.Hat.YapayZeka;
using OgretmenGundemi.Ortak;
using OgretmenGundemi.Veri;

namespace OgretmenGundemi.Sunumlar;

/// <summary>Hazır günlük ve haftalık sunumları planlar, kuyruktaki sunumları PDF'e çevirir.</summary>
public class SunumServisi(UygulamaDb db, IDosyaDeposu depo, IHttpClientFactory httpFabrikasi, AyarServisi ayarlar, ILogger<SunumServisi> gunluk)
{
    public const int HaftalikAlan = 4, HaftalikYz = 6, GunlukEnAz = 3, GunlukEnCok = 5;

    private IQueryable<IcerikBrans> Yayinlanan(int bransId, DateTime esik) => db.IcerikBranslari.AsNoTracking()
        .Where(x => x.BransId == bransId && x.Icerik.Durum == IcerikDurumu.Yayinda && x.Icerik.YayinaAlinma >= esik)
        // En değerli içerik: ekibin öne çıkardığı, branşla ilgisi yüksek, görselli ve yeni olan.
        .OrderByDescending(x => x.OneCikarilma != null).ThenByDescending(x => x.IlgiPuani).ThenByDescending(x => x.Icerik.GorselDosyasi != null).ThenByDescending(x => x.Icerik.YayinaAlinma);

    /// <summary>SNM-3: son 24 saatte branşa özel en az 3 içerik yoksa günlük sunum üretilmez.</summary>
    public async Task<bool> GunlukPlanla(Brans b, DateOnly gun, CancellationToken iptal)
    {
        if (await db.Sunumlar.AnyAsync(s => s.BransId == b.Id && s.Tur == SunumTuru.Gunluk && s.Tarih == gun && s.SahibiId == null, iptal)) return false;
        var secilen = await Yayinlanan(b.Id, DateTime.UtcNow.AddHours(-24)).Where(x => x.IlgiPuani >= 50).Take(GunlukEnCok).ToListAsync(iptal);
        if (secilen.Count < GunlukEnAz) return false;
        await Ekle(b, SunumTuru.Gunluk, gun, secilen.OrderBy(x => x.Bolum), iptal);
        return true;
    }

    /// <summary>
    /// SNM-1 ve SNM-2: 4 alan ve 6 yapay zeka haberi. Branşa özel içerik yetmezse genel içerikle, o da yetmezse
    /// diğer bölümle tamamlanır. Toplam 10 haber (20 sayfa) çıkmıyorsa sunum üretilmez, sonraki denemede yeniden bakılır.
    /// </summary>
    public async Task<bool> HaftalikPlanla(Brans b, DateOnly pazartesi, CancellationToken iptal)
    {
        if (await db.Sunumlar.AnyAsync(s => s.BransId == b.Id && s.Tur == SunumTuru.Haftalik && s.Tarih == pazartesi && s.SahibiId == null, iptal)) return false;
        var esik = DateTime.UtcNow.AddDays(-7);
        const int toplam = HaftalikAlan + HaftalikYz;
        var alan = await Yayinlanan(b.Id, esik).Where(x => x.Bolum == Bolum.Alan).Take(toplam).ToListAsync(iptal);
        var yz = await Yayinlanan(b.Id, esik).Where(x => x.Bolum == Bolum.YapayZeka).Take(toplam).ToListAsync(iptal);
        if (alan.Count + yz.Count < toplam) return false;
        var yzSayi = Math.Min(yz.Count, Math.Max(HaftalikYz, toplam - alan.Count));
        await Ekle(b, SunumTuru.Haftalik, pazartesi, alan.Take(toplam - yzSayi).Concat(yz.Take(yzSayi)), iptal);
        return true;
    }

    private async Task Ekle(Brans b, SunumTuru tur, DateOnly tarih, IEnumerable<IcerikBrans> secilen, CancellationToken iptal)
    {
        var s = new Sunum { Tur = tur, BransId = b.Id, Tarih = tarih, Baslik = b.Ad };
        s.Icerikler = secilen.Select((x, n) => new SunumIcerik { IcerikId = x.IcerikId, Bolum = x.Bolum, Sira = n }).ToList();
        db.Sunumlar.Add(s);
        try { await db.SaveChangesAsync(iptal); }
        catch (DbUpdateException) { db.ChangeTracker.Clear(); } // başka bir işleyici aynı sunumu eklemiş
    }

    /// <summary>Sıradaki sunumu ayırır; kişisel sunumlar önce, çünkü öğretmen ekranda bekliyor.</summary>
    public async Task<Guid?> Ayir(CancellationToken iptal) => (await db.Database.SqlQuery<Guid?>($"""
        UPDATE "Sunumlar" SET "DenemeSayisi" = "DenemeSayisi" + 1, "OlusturmaTarihi" = now()
        WHERE "Id" = (
            SELECT "Id" FROM "Sunumlar"
            WHERE "Durum" = 'Hazirlaniyor' AND ("DenemeSayisi" = 0 OR "OlusturmaTarihi" < now() - interval '3 minutes')
            ORDER BY "SahibiId" IS NULL, "OlusturmaTarihi" FOR UPDATE SKIP LOCKED LIMIT 1)
        RETURNING "Id" AS "Value"
        """).ToListAsync(iptal)).FirstOrDefault();

    public async Task Uret(Guid id, CancellationToken iptal)
    {
        var s = await db.Sunumlar.Include(x => x.Brans).Include(x => x.Icerikler).ThenInclude(x => x.Icerik).ThenInclude(x => x.Kaynak).FirstOrDefaultAsync(x => x.Id == id, iptal);
        if (s is null) return;
        var sure = Stopwatch.StartNew();
        try
        {
            // Sunum sıraya girdikten sonra yayından kaldırılan içerik PDF'e girmez.
            var icerikler = s.Icerikler.Where(x => x.Icerik.Durum == IcerikDurumu.Yayinda).OrderBy(x => x.Sira).ToList();
            if (icerikler.Count == 0) throw new InvalidOperationException("Seçilen içerikler artık yayında değil.");
            var gorselAcik = await ayarlar.Acik("gorselKullan");
            using var form = new MultipartFormDataContent();
            var slaytlar = new List<Slayt>();
            foreach (var x in icerikler)
            {
                var i = x.Icerik;
                string? dosya = null;
                if (gorselAcik && i.GorselDosyasi is not null && await depo.Oku(i.GorselDosyasi, iptal) is { } akis)
                {
                    dosya = $"g{x.Sira}.webp";
                    form.Add(new StreamContent(akis), "files", dosya);
                }
                slaytlar.Add(new(x.Bolum, i.Baslik!, i.Ozet!, i.Ayrintilar, i.NedenOnemli!, i.YayinciAdi ?? i.Kaynak.Ad, i.YayinTarihi, i.OzgunAdres, dosya));
            }
            var tarih = s.Tarih.ToString("d MMMM yyyy", Metin.Turkce);
            var (alt, donem) = s.Tur switch
            {
                SunumTuru.Gunluk => ("Günün eğitim gündemi", tarih),
                SunumTuru.Haftalik => ("Haftanın eğitim gündemi", $"{tarih} haftası"),
                _ => ("Kişisel seçki", tarih),
            };
            var html = SlaytSablonu.Html(s.Baslik, alt, donem, slaytlar, icerikler.Any(x => x.Icerik.Yazan == DenemeYazari.Imza));
            form.Add(new StringContent(html, System.Text.Encoding.UTF8, "text/html"), "files", "index.html");
            form.Add(new StringContent("true"), "preferCssPageSize");
            form.Add(new StringContent("true"), "printBackground");
            using var yanit = await httpFabrikasi.CreateClient("pdf").PostAsync("/forms/chromium/convert/html", form, iptal);
            if (!yanit.IsSuccessStatusCode) throw new HttpRequestException($"PDF servisi {(int)yanit.StatusCode} yanıtı verdi.");
            var pdf = await yanit.Content.ReadAsByteArrayAsync(iptal);
            using (var belge = UglyToad.PdfPig.PdfDocument.Open(pdf)) s.SayfaSayisi = belge.NumberOfPages;
            var yol = $"sunum/{s.Tarih:yyyy-MM}/{s.Id:N}.pdf";
            await depo.Yaz(yol, pdf, "application/pdf", iptal);
            s.Dosya = yol;
            s.Durum = SunumDurumu.Hazir;
            s.Hata = null;
        }
        catch (Exception h) when (!iptal.IsCancellationRequested)
        {
            gunluk.LogWarning(h, "Sunum üretilemedi: {Id}", id);
            s.Hata = Metin.Kes(h.Message, 300);
            if (s.DenemeSayisi >= 3 || h is InvalidOperationException) s.Durum = SunumDurumu.Hata;
        }
        db.IslemKayitlari.Add(new IslemKaydi { Adim = "Sunum", Basarili = s.Durum == SunumDurumu.Hazir, SureMs = (int)sure.ElapsedMilliseconds, Sonuc = s.Hata ?? $"{s.Baslik}, {s.Tur}, {s.SayfaSayisi} sayfa" });
        await db.SaveChangesAsync(iptal);
    }
}
