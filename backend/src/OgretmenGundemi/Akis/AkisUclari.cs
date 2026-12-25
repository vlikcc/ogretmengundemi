using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using OgretmenGundemi.Hat.YapayZeka;
using OgretmenGundemi.Hesap;
using OgretmenGundemi.Ortak;
using OgretmenGundemi.Veri;

namespace OgretmenGundemi.Akis;

public class Filtre
{
    public string? Q { get; set; }
    public string[]? Tur { get; set; }
    public int? Kaynak { get; set; }
    public string? Ulke { get; set; }
    public string? Etiket { get; set; }
    public DateOnly? Baslangic { get; set; }
    public DateOnly? Bitis { get; set; }
    public string? Brans { get; set; }
    public string? Bolum { get; set; }
    public int? Atla { get; set; }
}

public record BildirimIstegi(string? Aciklama);

public class Kart
{
    public Guid Id { get; set; }
    public string? Baslik { get; set; }
    public string? Ozet { get; set; }
    public string Kaynak { get; set; } = "";
    public string Ulke { get; set; } = "";
    public DateTime? YayinTarihi { get; set; }
    public DateTime? YayinaAlinma { get; set; }
    public string Tur { get; set; } = "";
    public bool Gorsel { get; set; }
    public bool Kayitli { get; set; }
    public bool YapayZeka { get; set; }
    public DateTime? KayitTarihi { get; set; }
}

public static class AkisUclari
{
    private const int SayfaBoyu = 20;

    public static void Esle(RouteGroupBuilder api)
    {
        var g = api.MapGroup("").RequireAuthorization();

        g.MapGet("/branslar", (UygulamaDb db) => db.Branslar.Where(b => b.Etkin).OrderBy(b => b.Sira).Select(b => new { b.Kod, b.Ad }).ToListAsync());

        g.MapGet("/akis/{kod}", async (string kod, [AsParameters] Filtre f, ClaimsPrincipal p, UygulamaDb db, AyarServisi ayar) =>
        {
            var b = await db.Branslar.FirstOrDefaultAsync(x => x.Kod == kod && x.Etkin);
            if (b is null) return Results.NotFound();
            var bolum = f.Bolum == "yapay-zeka" ? Bolum.YapayZeka : Bolum.Alan;
            f.Brans = kod;
            var sorgu = Suz(db, f, bolum);
            // AKS-2: öne çıkarılanlar ayrı ve üstte; süzgeç yokken ilk sayfada gösterilir.
            var suzgecYok = f is { Q: null, Tur: null or { Length: 0 }, Kaynak: null, Ulke: null, Etiket: null, Baslangic: null, Bitis: null };
            var esik = DateTime.UtcNow.AddDays(-14);
            List<Guid> oneCikan = suzgecYok
                ? await db.IcerikBranslari.Where(x => x.BransId == b.Id && x.Bolum == bolum && x.OneCikarilma > esik && x.Icerik.Durum == IcerikDurumu.Yayinda)
                    .OrderByDescending(x => x.OneCikarilma).Take(3).Select(x => x.IcerikId).ToListAsync()
                : [];
            var gorsel = await ayar.Acik("gorselKullan");
            var liste = await sorgu.Where(i => !oneCikan.Contains(i.Id)).OrderByDescending(i => i.YayinaAlinma).ThenByDescending(i => i.Id)
                .Skip(Math.Clamp(f.Atla ?? 0, 0, 5000)).Take(SayfaBoyu + 1).Select(KartYap(db, p.Id(), gorsel)).ToListAsync();
            var ust = oneCikan.Count == 0 || f.Atla > 0 ? [] : await db.Icerikler.AsNoTracking().Where(i => oneCikan.Contains(i.Id)).Select(KartYap(db, p.Id(), gorsel)).ToListAsync();
            var bugun = Zaman.Bugun();
            return Results.Ok(new
            {
                Brans = new { b.Kod, b.Ad },
                OneCikanlar = ust.OrderBy(k => oneCikan.IndexOf(k.Id)),
                Icerikler = liste.Take(SayfaBoyu),
                DahaVar = liste.Count > SayfaBoyu,
                Sunumlar = f.Atla > 0 ? null : await db.Sunumlar.Where(s => s.BransId == b.Id && s.SahibiId == null && s.Durum == SunumDurumu.Hazir
                        && (s.Tur == SunumTuru.Gunluk && s.Tarih == bugun || s.Tur == SunumTuru.Haftalik && s.Tarih >= bugun.AddDays(-7)))
                    .OrderByDescending(s => s.Tarih).Select(s => new { s.Id, Tur = s.Tur.ToString(), s.Tarih, s.SayfaSayisi, Icerik = s.Icerikler.Count }).ToListAsync(),
            });
        });

        g.MapGet("/ara", async ([AsParameters] Filtre f, ClaimsPrincipal p, UygulamaDb db, AyarServisi ayar) =>
        {
            Bolum? bolum = f.Bolum switch { "yapay-zeka" => Bolum.YapayZeka, "alan" => Bolum.Alan, _ => null };
            var sorgu = Suz(db, f, bolum);
            var ts = Metin.AramaSorgusu(f.Q);
            var sirali = ts is null ? sorgu.OrderByDescending(i => i.YayinaAlinma)
                : sorgu.OrderByDescending(i => i.AramaVektoru.Rank(EF.Functions.ToTsQuery("turkish", ts))).ThenByDescending(i => i.YayinaAlinma);
            var liste = await sirali.ThenBy(i => i.Id).Skip(Math.Clamp(f.Atla ?? 0, 0, 5000)).Take(SayfaBoyu).Select(KartYap(db, p.Id(), await ayar.Acik("gorselKullan"))).ToListAsync();
            var toplam = await sorgu.CountAsync();
            return new { Toplam = toplam, Icerikler = liste, DahaVar = (f.Atla ?? 0) + liste.Count < toplam };
        });

        // Süzgeç seçenekleri: yalnızca yayında karşılığı olanlar.
        g.MapGet("/suzgecler", async (string? brans, UygulamaDb db) =>
        {
            var s = db.Icerikler.AsNoTracking().Where(i => i.Durum == IcerikDurumu.Yayinda && (brans == null || i.Branslar.Any(b => b.Brans.Kod == brans)));
            return new
            {
                Kaynaklar = await s.GroupBy(i => new { i.KaynakId, i.Kaynak.Ad }).Select(x => new { Id = x.Key.KaynakId, x.Key.Ad }).OrderBy(x => x.Ad).ToListAsync(),
                Ulkeler = await s.Where(i => i.Kaynak.Ulke != "").Select(i => i.Kaynak.Ulke).Distinct().OrderBy(x => x).ToListAsync(),
                Etiketler = await s.SelectMany(i => i.Etiketler).GroupBy(e => e.Ad).OrderByDescending(x => x.Count()).ThenBy(x => x.Key).Take(60).Select(x => x.Key).ToListAsync(),
            };
        });

        g.MapGet("/icerik/{id:guid}", async (Guid id, ClaimsPrincipal p, UygulamaDb db, AyarServisi ayar) =>
        {
            var gorsel = await ayar.Acik("gorselKullan");
            var kisi = p.Id();
            var i = await db.Icerikler.AsNoTracking().Where(x => x.Id == id && x.Durum == IcerikDurumu.Yayinda).Select(x => new
            {
                x.Id, x.Baslik, x.Ozet, x.Ayrintilar, x.NedenOnemli, x.BolumOzetleri, Tur = x.Tur.ToString(), x.OzgunAdres, x.OzgunBaslik, x.OzgunDil,
                Kaynak = x.YayinciAdi ?? x.Kaynak.Ad, x.Kaynak.Ulke, x.YayinTarihi, x.PdfAdresi, x.SayfaSayisi, x.YayimlayanKurum, x.YalnizcaOzet, x.MetinKesildi,
                Gorsel = gorsel && x.GorselDosyasi != null, Deneme = x.Yazan == DenemeYazari.Imza,
                Kayitli = db.Kayitlar.Any(k => k.KullaniciId == kisi && k.IcerikId == x.Id),
                Bildirildi = db.HataBildirimleri.Any(h => h.BildirenId == kisi && h.IcerikId == x.Id && h.Durum == BildirimDurumu.Acik),
                Etiketler = x.Etiketler.Select(e => e.Ad).ToList(),
                Branslar = x.Branslar.Where(b => b.IlgiPuani >= 50).OrderByDescending(b => b.IlgiPuani).Select(b => new { b.Brans.Kod, b.Brans.Ad, Bolum = b.Bolum.ToString() }).ToList(),
            }).FirstOrDefaultAsync();
            if (i is null) return Results.NotFound();
            await Oturum.Etkinlik(db, kisi, 1);
            // ICR-6: ortak etiketi ve ortak branşı çok olan önce gelir.
            var ilgili = await db.Icerikler.AsNoTracking()
                .Where(x => x.Id != id && x.Durum == IcerikDurumu.Yayinda && x.Branslar.Any(b => db.IcerikBranslari.Any(y => y.IcerikId == id && y.BransId == b.BransId)))
                .OrderByDescending(x => x.Etiketler.Count(e => i.Etiketler.Contains(e.Ad)))
                .ThenByDescending(x => x.Branslar.Count(b => b.IlgiPuani >= 50 && db.IcerikBranslari.Any(y => y.IcerikId == id && y.BransId == b.BransId && y.IlgiPuani >= 50)))
                .ThenByDescending(x => x.YayinaAlinma).Take(4).Select(KartYap(db, kisi, gorsel)).ToListAsync();
            return Results.Ok(new { Icerik = i, Ilgili = ilgili });
        });

        g.MapGet("/gorsel/{id:guid}", async (Guid id, ClaimsPrincipal p, HttpContext http, UygulamaDb db, IDosyaDeposu depo, AyarServisi ayar) =>
        {
            var yetkili = p.HasClaim(Oturum.IkiAdim, "1") && !p.IsInRole(nameof(Rol.Ogretmen));
            var yol = await ayar.Acik("gorselKullan")
                ? await db.Icerikler.Where(x => x.Id == id && (x.Durum == IcerikDurumu.Yayinda || yetkili)).Select(x => x.GorselDosyasi).FirstOrDefaultAsync() : null;
            if (yol is null || await depo.Oku(yol) is not { } akis) return Results.NotFound();
            http.Response.Headers.CacheControl = "private, max-age=86400";
            return Results.Stream(akis, "image/webp");
        });

        // Ekibin yüklediği PDF'ler; yayımlanana kadar yalnızca yönetici açabilir.
        g.MapGet("/icerik/{id:guid}/pdf", async (Guid id, ClaimsPrincipal p, UygulamaDb db, IDosyaDeposu depo) =>
        {
            var yetkili = p.HasClaim(Oturum.IkiAdim, "1") && !p.IsInRole(nameof(Rol.Ogretmen));
            if (!await db.Icerikler.AnyAsync(x => x.Id == id && x.EkleyenId != null && (x.Durum == IcerikDurumu.Yayinda || yetkili)) || await depo.Oku($"pdf/{id:N}.pdf") is not { } akis) return Results.NotFound();
            return Results.Stream(akis, "application/pdf");
        });

        g.MapPut("/kayitlar/{id:guid}", async (Guid id, ClaimsPrincipal p, UygulamaDb db) =>
        {
            if (!await db.Icerikler.AnyAsync(x => x.Id == id && x.Durum == IcerikDurumu.Yayinda)) return Results.NotFound();
            await db.Database.ExecuteSqlAsync($"""INSERT INTO "Kayitlar" ("KullaniciId", "IcerikId", "KayitTarihi") VALUES ({p.Id()}, {id}, now()) ON CONFLICT DO NOTHING""");
            return Results.NoContent();
        });

        g.MapDelete("/kayitlar/{id:guid}", async (Guid id, ClaimsPrincipal p, UygulamaDb db) =>
        {
            var kisi = p.Id();
            await db.Kayitlar.Where(k => k.KullaniciId == kisi && k.IcerikId == id).ExecuteDeleteAsync();
            return Results.NoContent();
        });

        g.MapGet("/kayitlar", async (string? tur, ClaimsPrincipal p, UygulamaDb db, AyarServisi ayar) =>
        {
            var kisi = p.Id();
            IcerikTuru? t = Enum.TryParse<IcerikTuru>(tur, true, out var c) ? c : null;
            return await db.Kayitlar.Where(k => k.KullaniciId == kisi && k.Icerik.Durum == IcerikDurumu.Yayinda && (t == null || k.Icerik.Tur == t))
                .OrderByDescending(k => k.KayitTarihi).Take(500).Select(k => k.Icerik).AsNoTracking().Select(KartYap(db, kisi, await ayar.Acik("gorselKullan")))
                .OrderByDescending(k => k.KayitTarihi).ToListAsync();
        });

        g.MapPost("/icerik/{id:guid}/bildir", async (Guid id, BildirimIstegi i, ClaimsPrincipal p, UygulamaDb db) =>
        {
            var aciklama = i.Aciklama?.Trim() ?? "";
            if (aciklama.Length is < 5 or > 1000) return Results.ValidationProblem(new Dictionary<string, string[]> { ["aciklama"] = ["Hatayı kısaca anlatın (5-1000 karakter)."] });
            var kisi = p.Id();
            await using var islem = await db.Database.BeginTransactionAsync();
            // Satır kilidi: aynı anda gelen bildirimler sayımı bozamaz.
            var icerik = await db.Icerikler.FromSql($"""SELECT * FROM "Icerikler" WHERE "Id" = {id} AND "Durum" = 'Yayinda' FOR UPDATE""").FirstOrDefaultAsync();
            if (icerik is null) return Results.NotFound();
            if (await db.HataBildirimleri.AnyAsync(h => h.IcerikId == id && h.BildirenId == kisi && h.Durum == BildirimDurumu.Acik))
                return HesapUclari.Sorun("Bu içerik için açık bir bildiriminiz zaten var.", 409);
            db.HataBildirimleri.Add(new HataBildirimi { IcerikId = id, BildirenId = kisi, Aciklama = aciklama });
            // Üç farklı öğretmenin açık bildirimi içeriği yönetici bakana kadar gizler.
            if (await db.HataBildirimleri.CountAsync(h => h.IcerikId == id && h.Durum == BildirimDurumu.Acik) >= 2)
            {
                icerik.Durum = IcerikDurumu.Gizlendi;
                icerik.DurumNotu = "Üç hata bildirimi geldiği için otomatik gizlendi.";
            }
            await db.SaveChangesAsync();
            await islem.CommitAsync();
            return Results.NoContent();
        });
    }

    private static IQueryable<Icerik> Suz(UygulamaDb db, Filtre f, Bolum? bolum)
    {
        var s = db.Icerikler.AsNoTracking().Where(i => i.Durum == IcerikDurumu.Yayinda);
        if (f.Brans is { Length: > 0 } kod) s = s.Where(i => i.Branslar.Any(b => b.Brans.Kod == kod && (bolum == null || b.Bolum == bolum)));
        else if (bolum is not null) s = s.Where(i => i.Branslar.Any(b => b.Bolum == bolum));
        var turler = (f.Tur ?? []).SelectMany(t => t.Split(',')).Select(t => Enum.TryParse<IcerikTuru>(t, true, out var x) ? x : (IcerikTuru?)null).OfType<IcerikTuru>().ToArray();
        if (turler.Length > 0) s = s.Where(i => turler.Contains(i.Tur));
        if (f.Kaynak is { } k) s = s.Where(i => i.KaynakId == k);
        if (f.Ulke is { Length: > 0 } u) s = s.Where(i => i.Kaynak.Ulke == u);
        if (f.Etiket is { Length: > 0 } e) { var a = Metin.Slug(e); s = s.Where(i => i.Etiketler.Any(x => x.Anahtar == a)); }
        // Tarih süzgeci kartta görünen tarihe, yani kaynağın yayın tarihine bakar.
        if (f.Baslangic is { } bas) { var t = Zaman.GunBasi(bas); s = s.Where(i => (i.YayinTarihi ?? i.YayinaAlinma) >= t); }
        if (f.Bitis is { } bit) { var t = Zaman.GunBasi(bit.AddDays(1)); s = s.Where(i => (i.YayinTarihi ?? i.YayinaAlinma) < t); }
        if (f.Q is { Length: > 0 })
        {
            var ts = Metin.AramaSorgusu(f.Q);
            if (ts is null) return s.Where(i => false);
            var sade = Metin.Sade(f.Q);
            // Yazım farkları için üçlü harf benzerliği; tam metin eşleşmesinin yanında çalışır.
            s = s.Where(i => i.AramaVektoru.Matches(EF.Functions.ToTsQuery("turkish", ts)) || EF.Functions.TrigramsWordSimilarity(sade, i.AramaMetni) >= 0.5);
        }
        return s;
    }

    private static Expression<Func<Icerik, Kart>> KartYap(UygulamaDb db, Guid kisi, bool gorsel) => i => new Kart
    {
        Id = i.Id, Baslik = i.Baslik, Ozet = i.Ozet, Kaynak = i.YayinciAdi ?? i.Kaynak.Ad, Ulke = i.Kaynak.Ulke, YayinTarihi = i.YayinTarihi, YayinaAlinma = i.YayinaAlinma,
        Tur = i.Tur.ToString(), Gorsel = gorsel && i.GorselDosyasi != null, YapayZeka = i.Branslar.Any(b => b.Bolum == Bolum.YapayZeka),
        KayitTarihi = db.Kayitlar.Where(k => k.KullaniciId == kisi && k.IcerikId == i.Id).Select(k => (DateTime?)k.KayitTarihi).FirstOrDefault(),
        Kayitli = db.Kayitlar.Any(k => k.KullaniciId == kisi && k.IcerikId == i.Id),
    };
}
