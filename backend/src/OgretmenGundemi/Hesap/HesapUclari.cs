using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using OgretmenGundemi.Ortak;
using OgretmenGundemi.Veri;
using QRCoder;

namespace OgretmenGundemi.Hesap;

public record KayitIstegi(string? Ad, string? Eposta, string? Sifre, string? Il, string[]? Branslar, bool Aydinlatma, bool AcikRiza, string? Donus);
public record GirisIstegi(string? Eposta, string? Sifre, string? Kod);
public record EpostaIstegi(string? Eposta, string? Donus);
public record JetonIstegi(string? Jeton);
public record YeniSifreIstegi(string? Jeton, string? Sifre);
public record ProfilIstegi(string? Ad, string? Il, string[]? Branslar);
public record SifreDegistirIstegi(string? Eski, string? Yeni);
public record SilmeIstegi(string? Sifre);
public record KodIstegi(string? Kod);

public static class HesapUclari
{
    /// <summary>Aydınlatma metni değişince artırılır; hangi sürümün onaylandığı kullanıcıda saklanır.</summary>
    public const string AydinlatmaSurumu = "2026-12";

    public static readonly string[] Iller = ["Adana", "Adıyaman", "Afyonkarahisar", "Ağrı", "Aksaray", "Amasya", "Ankara", "Antalya", "Ardahan", "Artvin", "Aydın", "Balıkesir", "Bartın", "Batman", "Bayburt", "Bilecik", "Bingöl", "Bitlis", "Bolu", "Burdur", "Bursa", "Çanakkale", "Çankırı", "Çorum", "Denizli", "Diyarbakır", "Düzce", "Edirne", "Elazığ", "Erzincan", "Erzurum", "Eskişehir", "Gaziantep", "Giresun", "Gümüşhane", "Hakkâri", "Hatay", "Iğdır", "Isparta", "İstanbul", "İzmir", "Kahramanmaraş", "Karabük", "Karaman", "Kars", "Kastamonu", "Kayseri", "Kırıkkale", "Kırklareli", "Kırşehir", "Kilis", "Kocaeli", "Konya", "Kütahya", "Malatya", "Manisa", "Mardin", "Mersin", "Muğla", "Muş", "Nevşehir", "Niğde", "Ordu", "Osmaniye", "Rize", "Sakarya", "Samsun", "Siirt", "Sinop", "Sivas", "Şanlıurfa", "Şırnak", "Tekirdağ", "Tokat", "Trabzon", "Tunceli", "Uşak", "Van", "Yalova", "Yozgat", "Zonguldak", "Yurt dışı"];

    private static readonly PasswordHasher<Kullanici> Ozetleyici = new();
    private static readonly string BosOzet = Ozetleyici.HashPassword(null!, Guid.NewGuid().ToString());

    public static void Esle(RouteGroupBuilder api)
    {
        api.MapGet("/tanitim", async (UygulamaDb db, IConfiguration ayar) => new
        {
            Branslar = await db.Branslar.Where(b => b.Etkin).OrderBy(b => b.Sira).Select(b => new { b.Kod, b.Ad }).ToListAsync(),
            Iller,
            KaynakSayisi = await db.Kaynaklar.CountAsync(k => k.Etkin && k.Onayli && k.Toplayici != ToplayiciTuru.Elle),
            Iletisim = ayar["Site:Iletisim"],
        });

        var g = api.MapGroup("/hesap");
        var acik = g.MapGroup("").RequireRateLimiting("hesap");

        acik.MapPost("/kayit", async (KayitIstegi i, UygulamaDb db, IEpostaGonderici posta, IConfiguration ayar, ILoggerFactory gunluk) =>
        {
            var hata = new Dictionary<string, string[]>();
            var ad = i.Ad?.Trim() ?? "";
            if (ad.Length is < 3 or > 100) hata["ad"] = ["Adınızı ve soyadınızı yazın."];
            if (Eposta(i.Eposta) is not { } eposta) { hata["eposta"] = ["Geçerli bir e-posta adresi yazın."]; eposta = ""; }
            if (SifreHatasi(i.Sifre) is { } sh) hata["sifre"] = [sh];
            if (!Iller.Contains(i.Il)) hata["il"] = ["Görev yaptığınız ili seçin."];
            var branslar = await Branslar(db, i.Branslar);
            if (branslar.Count == 0) hata["branslar"] = ["En az bir branş seçin."];
            if (!i.Aydinlatma) hata["aydinlatma"] = ["Devam etmek için aydınlatma metnini okuduğunuzu onaylayın."];
            if (!i.AcikRiza) hata["acikRiza"] = ["Hesap açmak için açık rıza gerekir."];
            if (hata.Count > 0) return Results.ValidationProblem(hata);

            var var = await db.Kullanicilar.FirstOrDefaultAsync(k => k.Eposta == eposta);
            if (var?.DogrulamaTarihi is not null)
            {
                // Adresin kayıtlı olduğu ekranda söylenmez; yalnızca adresin sahibine bildirilir.
                await Dene(gunluk, () => posta.Gonder(eposta, "Öğretmen Gündemi hesabınız zaten var",
                    "Bu e-posta adresiyle yeniden kayıt olunmak istendi. Zaten bir hesabınız var; giriş yapabilir ya da şifrenizi yenileyebilirsiniz.\n\nBu isteği siz yapmadıysanız bir şey yapmanız gerekmez.", "Giriş yap", Adres(ayar, "/giris")));
                return Results.Accepted();
            }
            // Doğrulanmamış eski kayıt varsa yenisi onun yerine geçer.
            if (var is not null) { db.Kullanicilar.Remove(var); await db.SaveChangesAsync(); }
            var k = new Kullanici { Ad = ad, Eposta = eposta, Il = i.Il!, AydinlatmaSurumu = AydinlatmaSurumu };
            k.SifreOzeti = Ozetleyici.HashPassword(k, i.Sifre!);
            k.Branslar = branslar.Select((b, n) => new KullaniciBrans { BransId = b, Sira = n }).ToList();
            db.Kullanicilar.Add(k);
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException) { return Results.Accepted(); }
            await DogrulamaGonder(db, posta, ayar, gunluk, k, i.Donus);
            return Results.Accepted();
        });

        acik.MapPost("/dogrulama-gonder", async (EpostaIstegi i, UygulamaDb db, IEpostaGonderici posta, IConfiguration ayar, ILoggerFactory gunluk) =>
        {
            var e = Eposta(i.Eposta);
            var k = e is null ? null : await db.Kullanicilar.FirstOrDefaultAsync(x => x.Eposta == e && x.DogrulamaTarihi == null);
            if (k is not null) await DogrulamaGonder(db, posta, ayar, gunluk, k, i.Donus);
            return Results.Accepted();
        });

        acik.MapPost("/dogrula", async (JetonIstegi i, HttpContext http, UygulamaDb db, IConfiguration ayar) =>
        {
            if (await JetonKullan(db, i.Jeton, JetonTuru.EpostaDogrulama) is not { } k)
                return Sorun("Bağlantının süresi dolmuş ya da daha önce kullanılmış. Giriş yapmayı deneyin ya da yeni bağlantı isteyin.");
            k.DogrulamaTarihi ??= DateTime.UtcNow;
            // İlk yönetici, .env dosyasında adresi yazılı kişidir; adresin sahibi olduğunu doğrulayınca yetki alır.
            if (Eposta(ayar["Site:YoneticiEposta"]) == k.Eposta) k.Rol = Rol.Yonetici;
            await db.SaveChangesAsync();
            await Oturum.Ac(http, k, false);
            return Results.Ok(await Ben(db, k.Id, false));
        });

        acik.MapPost("/giris", async (GirisIstegi i, HttpContext http, UygulamaDb db, IDataProtectionProvider koruma) =>
        {
            const string yanlis = "E-posta ya da şifre yanlış.";
            var e = Eposta(i.Eposta);
            var k = e is null ? null : await db.Kullanicilar.FirstOrDefaultAsync(x => x.Eposta == e);
            if (k?.KilitBitis > DateTime.UtcNow) return Sorun("Çok sayıda hatalı deneme yapıldı. 15 dakika sonra yeniden deneyin.", 429);
            // Hesap yoksa da özet hesaplanır; yanıt süresi hesabın varlığını ele vermez.
            var sonuc = Ozetleyici.VerifyHashedPassword(k!, k?.SifreOzeti ?? BosOzet, i.Sifre ?? "");
            if (k is null) return Sorun(yanlis, 401);
            if (sonuc == PasswordVerificationResult.Failed) { await HataliGiris(db, k); return Sorun(yanlis, 401); }
            if (k.DogrulamaTarihi is null) return Results.Json(new { dogrulamaGerekli = true }, statusCode: 403);
            if (k.TotpEtkin)
            {
                if (string.IsNullOrEmpty(i.Kod)) return Results.Json(new { ikiAdimGerekli = true }, statusCode: 401);
                if (Totp.Dogrula(Koruyucu(koruma).Unprotect(k.TotpGizi!), i.Kod, k.TotpSonAdim) is not { } adim)
                { await HataliGiris(db, k); return Sorun("Doğrulama kodu yanlış ya da süresi dolmuş.", 401); }
                k.TotpSonAdim = adim;
            }
            if (sonuc == PasswordVerificationResult.SuccessRehashNeeded) k.SifreOzeti = Ozetleyici.HashPassword(k, i.Sifre!);
            k.HataliGiris = 0;
            k.KilitBitis = null;
            await db.SaveChangesAsync();
            await Oturum.Ac(http, k, k.TotpEtkin);
            return Results.Ok(await Ben(db, k.Id, k.TotpEtkin));
        });

        acik.MapPost("/sifre-unuttum", async (EpostaIstegi i, UygulamaDb db, IEpostaGonderici posta, IConfiguration ayar, ILoggerFactory gunluk) =>
        {
            var e = Eposta(i.Eposta);
            var k = e is null ? null : await db.Kullanicilar.FirstOrDefaultAsync(x => x.Eposta == e && x.DogrulamaTarihi != null);
            if (k is not null)
            {
                var jeton = await JetonUret(db, k, JetonTuru.SifreSifirlama, TimeSpan.FromHours(1));
                await Dene(gunluk, () => posta.Gonder(k.Eposta, "Şifrenizi yenileyin", $"Merhaba {k.Ad},\n\nŞifrenizi yenilemek için aşağıdaki bağlantıyı kullanın. Bağlantı 1 saat geçerlidir.\n\nBu isteği siz yapmadıysanız bir şey yapmanız gerekmez; şifreniz değişmez.",
                    "Şifremi yenile", Adres(ayar, $"/sifre-yenile?jeton={jeton}")));
            }
            return Results.Accepted();
        });

        acik.MapPost("/sifre-yenile", async (YeniSifreIstegi i, UygulamaDb db, IMemoryCache bellek) =>
        {
            if (SifreHatasi(i.Sifre) is { } sh) return Results.ValidationProblem(new Dictionary<string, string[]> { ["sifre"] = [sh] });
            if (await JetonKullan(db, i.Jeton, JetonTuru.SifreSifirlama) is not { } k) return Sorun("Bağlantının süresi dolmuş ya da daha önce kullanılmış. Yeni bir bağlantı isteyin.");
            SifreYaz(k, i.Sifre!);
            await db.SaveChangesAsync();
            Oturum.Unut(bellek, k.Id);
            return Results.NoContent();
        });

        g.MapPost("/cikis", async (HttpContext http) => { await http.SignOutAsync(); return Results.NoContent(); });

        // Giriş yapılmamışsa 401 yerine boş döner; tanıtım sayfası konsola hata düşürmeden sorar.
        g.MapGet("/ben", async (ClaimsPrincipal p, UygulamaDb db) =>
            Results.Json(p.Identity?.IsAuthenticated == true ? await Ben(db, p.Id(), p.HasClaim(Oturum.IkiAdim, "1")) : null));

        var kisi = g.MapGroup("").RequireAuthorization();

        kisi.MapPut("/profil", async (ProfilIstegi i, ClaimsPrincipal p, UygulamaDb db) =>
        {
            var hata = new Dictionary<string, string[]>();
            if (i.Ad?.Trim().Length is not (>= 3 and <= 100)) hata["ad"] = ["Adınızı ve soyadınızı yazın."];
            if (!Iller.Contains(i.Il)) hata["il"] = ["Görev yaptığınız ili seçin."];
            var branslar = await Branslar(db, i.Branslar);
            if (branslar.Count == 0) hata["branslar"] = ["En az bir branş seçin."];
            if (hata.Count > 0) return Results.ValidationProblem(hata);
            var k = await db.Kullanicilar.Include(x => x.Branslar).FirstAsync(x => x.Id == p.Id());
            k.Ad = i.Ad!.Trim();
            k.Il = i.Il!;
            k.Branslar.RemoveAll(b => !branslar.Contains(b.BransId));
            foreach (var (b, n) in branslar.Select((b, n) => (b, n)))
                if (k.Branslar.FirstOrDefault(x => x.BransId == b) is { } v) v.Sira = n; else k.Branslar.Add(new KullaniciBrans { BransId = b, Sira = n });
            await db.SaveChangesAsync();
            return Results.Ok(await Ben(db, k.Id, p.HasClaim(Oturum.IkiAdim, "1")));
        });

        kisi.MapPost("/sifre", async (SifreDegistirIstegi i, ClaimsPrincipal p, HttpContext http, UygulamaDb db, IMemoryCache bellek) =>
        {
            if (SifreHatasi(i.Yeni) is { } sh) return Results.ValidationProblem(new Dictionary<string, string[]> { ["yeni"] = [sh] });
            var k = await db.Kullanicilar.FirstAsync(x => x.Id == p.Id());
            if (!SifreDogru(k, i.Eski)) return Results.ValidationProblem(new Dictionary<string, string[]> { ["eski"] = ["Şu anki şifreniz yanlış."] });
            SifreYaz(k, i.Yeni!);
            await db.SaveChangesAsync();
            Oturum.Unut(bellek, k.Id);
            await Oturum.Ac(http, k, p.HasClaim(Oturum.IkiAdim, "1"));
            return Results.NoContent();
        }).RequireRateLimiting("hesap");

        // HES-5: kayıtlar, kişisel sunumlar ve etkinlik geçmişi hemen silinir; bildirim ve indirme sayıları kimliksiz kalır.
        kisi.MapPost("/sil", async (SilmeIstegi i, ClaimsPrincipal p, HttpContext http, UygulamaDb db, IDosyaDeposu depo, IMemoryCache bellek) =>
        {
            var k = await db.Kullanicilar.FirstAsync(x => x.Id == p.Id());
            if (!SifreDogru(k, i.Sifre)) return Results.ValidationProblem(new Dictionary<string, string[]> { ["sifre"] = ["Şifreniz yanlış."] });
            foreach (var d in await db.Sunumlar.Where(s => s.SahibiId == k.Id && s.Dosya != null).Select(s => s.Dosya!).ToListAsync()) await depo.Sil(d);
            db.Kullanicilar.Remove(k);
            await db.SaveChangesAsync();
            Oturum.Unut(bellek, k.Id);
            await http.SignOutAsync();
            return Results.NoContent();
        }).RequireRateLimiting("hesap");

        kisi.MapPost("/iki-adim/kur", async (ClaimsPrincipal p, UygulamaDb db, IDataProtectionProvider koruma) =>
        {
            var k = await db.Kullanicilar.FirstAsync(x => x.Id == p.Id());
            if (k.TotpEtkin) return Sorun("İki adımlı doğrulama zaten açık.");
            var giz = Totp.YeniGiz();
            k.TotpGizi = Koruyucu(koruma).Protect(giz);
            await db.SaveChangesAsync();
            var ad = Uri.EscapeDataString("Öğretmen Gündemi");
            using var qr = QRCodeGenerator.GenerateQrCode($"otpauth://totp/{ad}:{Uri.EscapeDataString(k.Eposta)}?secret={giz}&issuer={ad}", QRCodeGenerator.ECCLevel.M);
            using var png = new PngByteQRCode(qr);
            return Results.Ok(new { giz, qr = "data:image/png;base64," + Convert.ToBase64String(png.GetGraphic(6)) });
        });

        kisi.MapPost("/iki-adim/onayla", async (KodIstegi i, ClaimsPrincipal p, HttpContext http, UygulamaDb db, IDataProtectionProvider koruma) =>
        {
            var k = await db.Kullanicilar.FirstAsync(x => x.Id == p.Id());
            if (k.TotpGizi is null || Totp.Dogrula(Koruyucu(koruma).Unprotect(k.TotpGizi), i.Kod, k.TotpSonAdim) is not { } adim)
                return Sorun("Kod yanlış ya da süresi dolmuş. Uygulamadaki güncel kodu yazın.");
            k.TotpSonAdim = adim;
            k.TotpEtkin = true;
            await db.SaveChangesAsync();
            await Oturum.Ac(http, k, true);
            return Results.Ok(await Ben(db, k.Id, true));
        }).RequireRateLimiting("hesap");
    }

    private static IDataProtector Koruyucu(IDataProtectionProvider p) => p.CreateProtector("totp");

    private static async Task<object?> Ben(UygulamaDb db, Guid id, bool ikiAdim) => await db.Kullanicilar.Where(k => k.Id == id).Select(k => new
    {
        k.Ad, k.Eposta, k.Il, Rol = k.Rol.ToString(), k.TotpEtkin,
        YonetimAcik = k.Rol != Rol.Ogretmen && ikiAdim,
        Branslar = k.Branslar.OrderBy(b => b.Sira).Select(b => new { b.Brans.Kod, b.Brans.Ad }).ToList(),
    }).FirstOrDefaultAsync();

    private static async Task<List<int>> Branslar(UygulamaDb db, string[]? kodlar)
    {
        var istek = (kodlar ?? []).Distinct().Take(10).ToArray();
        var var = await db.Branslar.Where(b => b.Etkin && istek.Contains(b.Kod)).ToDictionaryAsync(b => b.Kod, b => b.Id);
        return istek.Where(var.ContainsKey).Select(k => var[k]).ToList();
    }

    public static string? Eposta(string? s)
    {
        s = s?.Trim().ToLowerInvariant();
        return s is { Length: > 5 and <= 200 } && MailAddress.TryCreate(s, out var m) && m.Address == s && m.Host.Contains('.') ? s : null;
    }

    private static string? SifreHatasi(string? s) => s switch
    {
        null or { Length: < 10 } => "Şifre en az 10 karakter olmalı.",
        { Length: > 200 } => "Şifre çok uzun.",
        _ when s.Distinct().Count() < 5 => "Daha az tahmin edilebilir bir şifre seçin.",
        _ => null,
    };

    private static bool SifreDogru(Kullanici k, string? s) => k.SifreOzeti is not null && Ozetleyici.VerifyHashedPassword(k, k.SifreOzeti, s ?? "") != PasswordVerificationResult.Failed;

    private static void SifreYaz(Kullanici k, string sifre)
    {
        k.SifreOzeti = Ozetleyici.HashPassword(k, sifre);
        k.GuvenlikDamgasi = Guid.NewGuid().ToString("N");
        k.HataliGiris = 0;
        k.KilitBitis = null;
    }

    private static async Task HataliGiris(UygulamaDb db, Kullanici k)
    {
        if (++k.HataliGiris >= 8) { k.HataliGiris = 0; k.KilitBitis = DateTime.UtcNow.AddMinutes(15); }
        await db.SaveChangesAsync();
    }

    private static string Ozet(string jeton) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(jeton)));

    private static async Task<string> JetonUret(UygulamaDb db, Kullanici k, JetonTuru tur, TimeSpan sure)
    {
        await db.Jetonlar.Where(j => j.KullaniciId == k.Id && j.Tur == tur).ExecuteDeleteAsync();
        var jeton = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        db.Jetonlar.Add(new Jeton { KullaniciId = k.Id, Tur = tur, Ozet = Ozet(jeton), SonGecerlilik = DateTime.UtcNow + sure });
        await db.SaveChangesAsync();
        return jeton;
    }

    private static async Task<Kullanici?> JetonKullan(UygulamaDb db, string? jeton, JetonTuru tur)
    {
        if (string.IsNullOrEmpty(jeton)) return null;
        var ozet = Ozet(jeton);
        var j = await db.Jetonlar.Include(x => x.Kullanici).FirstOrDefaultAsync(x => x.Ozet == ozet && x.Tur == tur && x.SonGecerlilik > DateTime.UtcNow);
        if (j is null || await db.Jetonlar.Where(x => x.Id == j.Id).ExecuteDeleteAsync() == 0) return null;
        db.Entry(j).State = EntityState.Detached;
        return j.Kullanici;
    }

    private static async Task DogrulamaGonder(UygulamaDb db, IEpostaGonderici posta, IConfiguration ayar, ILoggerFactory gunluk, Kullanici k, string? donus)
    {
        var jeton = await JetonUret(db, k, JetonTuru.EpostaDogrulama, TimeSpan.FromDays(1));
        var ek = donus is not null && donus.StartsWith('/') && !donus.StartsWith("//") ? "&donus=" + Uri.EscapeDataString(donus) : "";
        await Dene(gunluk, () => posta.Gonder(k.Eposta, "E-postanızı doğrulayın", $"Merhaba {k.Ad},\n\nÖğretmen Gündemi hesabınızı etkinleştirmek için e-postanızı doğrulayın. Bağlantı 24 saat geçerlidir.",
            "E-postamı doğrula", Adres(ayar, $"/dogrula?jeton={jeton}{ek}")));
    }

    private static async Task Dene(ILoggerFactory gunluk, Func<Task> gonder)
    {
        try { await gonder(); }
        catch (Exception h) { gunluk.CreateLogger("Eposta").LogError(h, "E-posta gönderilemedi"); }
    }

    private static string Adres(IConfiguration ayar, string yol) => (ayar["Site:Adres"] ?? "").TrimEnd('/') + yol;

    public static IResult Sorun(string mesaj, int kod = 400) => Results.Problem(title: mesaj, statusCode: kod);
}
