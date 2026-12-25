using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace OgretmenGundemi.Test;

public class HesapTestleri(Ortam o)
{
    [Theory]
    [InlineData("/api/akis/turkce"), InlineData("/api/ara?q=okuma"), InlineData("/api/kayitlar"), InlineData("/api/sunumlar"), InlineData("/api/branslar"), InlineData("/api/yonetim/ozet")]
    public async Task Girissiz_kullanici_hicbir_icerige_erisemez(string yol) => Assert.Equal(HttpStatusCode.Unauthorized, (await o.CreateClient().GetAsync(yol)).StatusCode);

    [Fact]
    public async Task Tanitim_giris_istemez() => Assert.Equal(25, (await o.CreateClient().Al("/api/tanitim"))["branslar"]!.AsArray().Count);

    [Fact]
    public async Task Eposta_dogrulanmadan_giris_yapilamaz()
    {
        var e = Ortam.YeniEposta();
        var c = o.CreateClient();
        await c.PostAsJsonAsync("/api/hesap/kayit", Ortam.KayitIstegi(e));
        var y = await c.PostAsJsonAsync("/api/hesap/giris", new { eposta = e, sifre = Ortam.Sifre });
        Assert.Equal(HttpStatusCode.Forbidden, y.StatusCode);
        Assert.Contains("dogrulamaGerekli", await y.Content.ReadAsStringAsync());
        var jeton = o.Postalar.Jeton(e);
        await c.Gonder("/api/hesap/dogrula", new { jeton });
        Assert.Equal(e, (await c.Al("/api/hesap/ben"))["eposta"]!.GetValue<string>());
        Assert.False((await c.PostAsJsonAsync("/api/hesap/dogrula", new { jeton })).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Riza_ve_brans_zorunludur()
    {
        var y = await o.CreateClient().PostAsJsonAsync("/api/hesap/kayit", new { ad = "A", eposta = "x", sifre = "kisa", il = "Yok", branslar = Array.Empty<string>() });
        Assert.Equal(HttpStatusCode.BadRequest, y.StatusCode);
        var m = await y.Content.ReadAsStringAsync();
        foreach (var a in new[] { "ad", "eposta", "sifre", "il", "branslar", "aydinlatma", "acikRiza" }) Assert.Contains($"\"{a}\"", m);
    }

    [Fact]
    public async Task Kayitli_adres_disari_belli_edilmez()
    {
        var e = Ortam.YeniEposta();
        await o.Ogretmen(e);
        Assert.Equal(HttpStatusCode.Accepted, (await o.CreateClient().PostAsJsonAsync("/api/hesap/kayit", Ortam.KayitIstegi(e))).StatusCode);
        var a = await o.CreateClient().PostAsJsonAsync("/api/hesap/sifre-unuttum", new { eposta = e });
        var b = await o.CreateClient().PostAsJsonAsync("/api/hesap/sifre-unuttum", new { eposta = Ortam.YeniEposta() });
        Assert.Equal(a.StatusCode, b.StatusCode);
        Assert.Equal(await a.Content.ReadAsStringAsync(), await b.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Sifre_yenilenince_eski_oturum_duser()
    {
        var e = Ortam.YeniEposta();
        var eski = await o.Ogretmen(e);
        var c = o.CreateClient();
        var once = o.Postalar.Say(e);
        await c.Gonder("/api/hesap/sifre-unuttum", new { eposta = e });
        SpinWait.SpinUntil(() => o.Postalar.Say(e) > once, 5000);
        await c.Gonder("/api/hesap/sifre-yenile", new { jeton = o.Postalar.Jeton(e), sifre = "bambaska-bir-sifre" });
        Assert.Equal(HttpStatusCode.Unauthorized, (await eski.GetAsync("/api/kayitlar")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.PostAsJsonAsync("/api/hesap/giris", new { eposta = e, sifre = Ortam.Sifre })).StatusCode);
        await c.Gonder("/api/hesap/giris", new { eposta = e, sifre = "bambaska-bir-sifre" });
    }

    [Fact]
    public async Task Hesap_silinince_kisisel_veri_kalmaz()
    {
        var e = Ortam.YeniEposta();
        var c = await o.Ogretmen(e);
        var i = await o.Icerik("Silinecek hesabın kaydı");
        (await c.PutAsync($"/api/kayitlar/{i.Id}", null)).EnsureSuccessStatusCode();
        await c.Gonder($"/api/icerik/{i.Id}/bildir", new { aciklama = "Tarih yanlış yazılmış." });
        Assert.False((await c.PostAsJsonAsync("/api/hesap/sil", new { sifre = "yanlis-sifre-123" })).IsSuccessStatusCode);
        await c.Gonder("/api/hesap/sil", new { sifre = Ortam.Sifre });
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/kayitlar")).StatusCode);
        await o.Vt(async (db, _) =>
        {
            Assert.False(await db.Kullanicilar.AnyAsync(k => k.Eposta == e));
            Assert.False(await db.Kayitlar.AnyAsync(k => k.IcerikId == i.Id));
            Assert.Null((await db.HataBildirimleri.SingleAsync(h => h.IcerikId == i.Id)).BildirenId);
        });
    }

    [Fact]
    public async Task Yonetim_ogretmene_kapali_yoneticiye_iki_adimla_acik()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await (await o.Ogretmen()).GetAsync("/api/yonetim/kaynaklar")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await (await o.Yonetici()).GetAsync("/api/yonetim/kaynaklar")).StatusCode);
        var y = await o.CreateClient().PostAsJsonAsync("/api/hesap/giris", new { eposta = Ortam.YoneticiEposta, sifre = Ortam.Sifre });
        Assert.Equal(HttpStatusCode.Unauthorized, y.StatusCode);
        Assert.Contains("ikiAdimGerekli", await y.Content.ReadAsStringAsync());
    }
}
