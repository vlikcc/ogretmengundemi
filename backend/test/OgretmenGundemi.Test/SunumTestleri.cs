using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OgretmenGundemi.Ortak;
using OgretmenGundemi.Sunumlar;
using OgretmenGundemi.Veri;

namespace OgretmenGundemi.Test;

public class SunumTestleri(Ortam o)
{
    [Fact]
    public async Task Haftalik_sunum_4_alan_6_yapay_zeka_iceren_22_sayfadir()
    {
        for (var n = 0; n < 9; n++) { await o.Icerik($"Coğrafya alan {n}", "cografya"); await o.Icerik($"Coğrafya yz {n}", "cografya", bolum: Bolum.YapayZeka); }
        await o.Vt(async (db, s) =>
        {
            var servis = s.GetRequiredService<SunumServisi>();
            var b = await db.Branslar.SingleAsync(x => x.Kod == "cografya");
            var p = Zaman.HaftaBasi(Zaman.Bugun());
            Assert.True(await servis.HaftalikPlanla(b, p, default));
            Assert.False(await servis.HaftalikPlanla(b, p, default));
            var id = (await db.Sunumlar.SingleAsync(x => x.BransId == b.Id)).Id;
            await servis.Uret(id, default);
            var h = await db.Sunumlar.Include(x => x.Icerikler).SingleAsync(x => x.Id == id);
            Assert.Equal((4, 6), (h.Icerikler.Count(x => x.Bolum == Bolum.Alan), h.Icerikler.Count(x => x.Bolum == Bolum.YapayZeka)));
            Assert.Equal((SunumDurumu.Hazir, 22), (h.Durum, h.SayfaSayisi));
        });
        var c = await o.Ogretmen();
        var id2 = (await c.Al("/api/sunumlar/brans/cografya"))["sunumlar"]![0]!["id"]!.GetValue<string>();
        Assert.Equal("application/pdf", (await c.GetAsync($"/api/sunumlar/{id2}/indir")).Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Yeterli_icerik_yoksa_sunum_planlanmaz() => await o.Vt(async (db, s) =>
    {
        var b = await db.Branslar.SingleAsync(x => x.Kod == "almanca");
        Assert.False(await s.GetRequiredService<SunumServisi>().HaftalikPlanla(b, Zaman.HaftaBasi(Zaman.Bugun()), default));
        Assert.False(await s.GetRequiredService<SunumServisi>().GunlukPlanla(b, Zaman.Bugun(), default));
    });

    [Fact]
    public async Task Kisisel_sunum_sirayi_korur_ve_yalniz_sahibine_aciktir()
    {
        var c = await o.Ogretmen();
        var ids = new List<Guid>();
        foreach (var ad in new[] { "Seçki A", "Seçki B", "Seçki C" }) { var i = await o.Icerik(ad); ids.Insert(0, i.Id); (await c.PutAsync($"/api/kayitlar/{i.Id}", null)).EnsureSuccessStatusCode(); }
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/sunumlar", new { baslik = "Az", icerikler = ids.Take(2) })).StatusCode);
        var kayitsiz = await o.Icerik("Kaydedilmemiş");
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsJsonAsync("/api/sunumlar", new { baslik = "Kayıtsız", icerikler = ids.Take(2).Append(kayitsiz.Id) })).StatusCode);
        var id = Guid.Parse((await c.Gonder("/api/sunumlar", new { baslik = "Zümre <b>sunumu</b>", icerikler = ids }))["id"]!.GetValue<string>());
        await o.Vt((_, s) => s.GetRequiredService<SunumServisi>().Uret(id, default));
        var html = o.Pdf.Istekler.Single(ham => WebUtility.HtmlDecode(ham) is var h && h.Contains("Seçki A") && h.Contains("Seçki C"));
        Assert.DoesNotContain("<b>sunumu</b>", html);
        html = WebUtility.HtmlDecode(html);
        Assert.True(html.IndexOf("Seçki C", StringComparison.Ordinal) < html.IndexOf("Seçki A", StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync($"/api/sunumlar/{id}/indir")).StatusCode);
        var baska = await o.Ogretmen();
        Assert.Equal(HttpStatusCode.NotFound, (await baska.GetAsync($"/api/sunumlar/{id}/indir")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await baska.DeleteAsync($"/api/sunumlar/{id}")).StatusCode);
    }
}
