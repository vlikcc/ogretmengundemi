using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using OgretmenGundemi.Ortak;
using OgretmenGundemi.Veri;

namespace OgretmenGundemi.Hesap;

/// <summary>
/// Oturum açma, kimliğin nasıl doğrulandığından bağımsızdır: bugün şifre, ileride MEBBİS gibi bir harici sağlayıcı
/// kullanıcıyı bulup aynı yöntemi çağırır (HES-6).
/// </summary>
public static class Oturum
{
    public const string Damga = "damga", IkiAdim = "ikiadim", YonetimIlkesi = "yonetim";

    public static Task Ac(HttpContext http, Kullanici k, bool ikiAdim) => http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
        new ClaimsPrincipal(new ClaimsIdentity([
            new(ClaimTypes.NameIdentifier, k.Id.ToString()), new(ClaimTypes.Role, k.Rol.ToString()),
            new(Damga, k.GuvenlikDamgasi), new(IkiAdim, ikiAdim ? "1" : "0")], CookieAuthenticationDefaults.AuthenticationScheme)),
        new AuthenticationProperties { IsPersistent = true });

    public static Guid Id(this ClaimsPrincipal p) => Guid.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>Silinen, şifresi ya da rolü değişen kullanıcının eski oturumu en geç bir dakikada düşer.</summary>
    public static async Task Denetle(CookieValidatePrincipalContext c)
    {
        var bellek = c.HttpContext.RequestServices.GetRequiredService<IMemoryCache>();
        var id = c.Principal!.Id();
        var damga = await bellek.GetOrCreateAsync(("damga", id), async g =>
        {
            g.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1);
            var db = c.HttpContext.RequestServices.GetRequiredService<UygulamaDb>();
            await Etkinlik(db, id, 0);
            return await db.Kullanicilar.Where(k => k.Id == id).Select(k => k.GuvenlikDamgasi).FirstOrDefaultAsync();
        });
        if (damga is null || damga != c.Principal!.FindFirstValue(Damga)) { c.RejectPrincipal(); await c.HttpContext.SignOutAsync(); }
    }

    public static void Unut(IMemoryCache bellek, Guid id) => bellek.Remove(("damga", id));

    public static Task Etkinlik(UygulamaDb db, Guid id, int acilan) => db.Database.ExecuteSqlAsync($"""
        INSERT INTO "GunlukEtkinlikler" ("KullaniciId", "Gun", "AcilanIcerik")
        SELECT "Id", {Zaman.Bugun()}, {acilan} FROM "Kullanicilar" WHERE "Id" = {id}
        ON CONFLICT ("KullaniciId", "Gun") DO UPDATE SET "AcilanIcerik" = "GunlukEtkinlikler"."AcilanIcerik" + {acilan}
        """);
}
