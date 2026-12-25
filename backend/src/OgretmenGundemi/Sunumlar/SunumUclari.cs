using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using OgretmenGundemi.Hesap;
using OgretmenGundemi.Ortak;
using OgretmenGundemi.Veri;

namespace OgretmenGundemi.Sunumlar;

public record KisiselSunumIstegi(string? Baslik, Guid[]? Icerikler);

public static class SunumUclari
{
    public static void Esle(RouteGroupBuilder api)
    {
        var g = api.MapGroup("/sunumlar").RequireAuthorization();

        // SNM-7: branşın geçmiş sunumları.
        g.MapGet("/brans/{kod}", async (string kod, UygulamaDb db) =>
        {
            var b = await db.Branslar.FirstOrDefaultAsync(x => x.Kod == kod);
            return b is null ? Results.NotFound() : Results.Ok(new
            {
                Brans = new { b.Kod, b.Ad },
                Sunumlar = await db.Sunumlar.Where(s => s.BransId == b.Id && s.SahibiId == null && s.Durum == SunumDurumu.Hazir).OrderByDescending(s => s.Tarih).ThenBy(s => s.Tur).Take(200)
                    .Select(s => new { s.Id, Tur = s.Tur.ToString(), s.Tarih, s.SayfaSayisi, Icerik = s.Icerikler.Count }).ToListAsync(),
            });
        });

        g.MapGet("/", async (ClaimsPrincipal p, UygulamaDb db) =>
        {
            var kisi = p.Id();
            return await db.Sunumlar.Where(s => s.SahibiId == kisi).OrderByDescending(s => s.Id)
                .Select(s => new { s.Id, s.Baslik, s.Tarih, Durum = s.Durum.ToString(), s.SayfaSayisi, Icerik = s.Icerikler.Count, s.Hata }).ToListAsync();
        });

        // SNM-6: kaydedilenlerden 3-15 içerik, öğretmenin verdiği sırayla.
        g.MapPost("/", async (KisiselSunumIstegi i, ClaimsPrincipal p, UygulamaDb db) =>
        {
            var kisi = p.Id();
            var secilen = (i.Icerikler ?? []).Distinct().ToList();
            if (secilen.Count is < 3 or > 15) return HesapUclari.Sorun("Sunum için 3 ile 15 arasında içerik seçin.");
            var baslik = i.Baslik?.Trim() is { Length: > 0 } y ? Metin.Kes(y, 90) : "Seçtiğim gündem";
            var uygun = await db.Kayitlar.Where(k => k.KullaniciId == kisi && secilen.Contains(k.IcerikId) && k.Icerik.Durum == IcerikDurumu.Yayinda)
                .Select(k => new { k.IcerikId, Yz = k.Icerik.Branslar.Any(b => b.Bolum == Bolum.YapayZeka) }).ToDictionaryAsync(x => x.IcerikId, x => x.Yz);
            if (uygun.Count != secilen.Count) return HesapUclari.Sorun("Seçtiğiniz içeriklerden bazıları artık kayıtlı ya da yayında değil. Sayfayı yenileyip yeniden seçin.", 409);
            if (await db.Sunumlar.CountAsync(s => s.SahibiId == kisi && s.Durum == SunumDurumu.Hazirlaniyor) >= 3) return HesapUclari.Sorun("Hazırlanan sunumlarınız bitince yeni sunum isteyebilirsiniz.", 429);
            var s = new Sunum { Tur = SunumTuru.Kisisel, SahibiId = kisi, Baslik = baslik, Tarih = Zaman.Bugun() };
            s.Icerikler = secilen.Select((id, n) => new SunumIcerik { IcerikId = id, Sira = n, Bolum = uygun[id] ? Bolum.YapayZeka : Bolum.Alan }).ToList();
            db.Sunumlar.Add(s);
            await db.SaveChangesAsync();
            return Results.Accepted(null as string, new { s.Id });
        });

        g.MapGet("/{id:guid}/indir", async (Guid id, ClaimsPrincipal p, UygulamaDb db, IDosyaDeposu depo) =>
        {
            var kisi = p.Id();
            var s = await db.Sunumlar.AsNoTracking().Include(x => x.Brans).FirstOrDefaultAsync(x => x.Id == id && x.Durum == SunumDurumu.Hazir && (x.SahibiId == null || x.SahibiId == kisi));
            if (s?.Dosya is null || await depo.Oku(s.Dosya) is not { } akis) return Results.NotFound();
            db.SunumIndirmeleri.Add(new SunumIndirme { SunumId = id, KullaniciId = kisi });
            await db.SaveChangesAsync();
            var tur = s.Tur switch { SunumTuru.Gunluk => "gunluk", SunumTuru.Haftalik => "haftalik", _ => Metin.Slug(s.Baslik) };
            return Results.File(akis, "application/pdf", $"ogretmen-gundemi-{(s.Brans is null ? "" : s.Brans.Kod + "-")}{tur}-{s.Tarih:yyyy-MM-dd}.pdf");
        });

        g.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal p, UygulamaDb db, IDosyaDeposu depo) =>
        {
            var kisi = p.Id();
            var s = await db.Sunumlar.FirstOrDefaultAsync(x => x.Id == id && x.SahibiId == kisi);
            if (s is null) return Results.NotFound();
            if (s.Dosya is not null) await depo.Sil(s.Dosya);
            db.Sunumlar.Remove(s);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }
}
