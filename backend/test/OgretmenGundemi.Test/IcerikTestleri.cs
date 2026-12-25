using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using OgretmenGundemi.Veri;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace OgretmenGundemi.Test;

public class IcerikTestleri(Ortam o)
{
    [Fact]
    public async Task Akis_bolumlere_ayrilir_ve_one_cikan_ustte_durur()
    {
        var c = await o.Ogretmen();
        var alan = await o.Icerik("Kimya alan haberi", "kimya");
        var yz = await o.Icerik("Kimya yapay zeka haberi", "kimya", bolum: Bolum.YapayZeka);
        await o.Icerik("Taslak kimya haberi", "kimya", i => i.Durum = IcerikDurumu.OnayBekliyor);
        Assert.Equal([alan.Baslik!], (await c.Al("/api/akis/kimya")).Basliklar());
        Assert.Equal([yz.Baslik!], (await c.Al("/api/akis/kimya?bolum=yapay-zeka")).Basliklar());
        await (await o.Yonetici()).Gonder($"/api/yonetim/icerikler/{alan.Id}/one-cikar", new { acik = true });
        var a = await c.Al("/api/akis/kimya");
        Assert.Empty(a.Basliklar());
        Assert.Equal(alan.Baslik, a["oneCikanlar"]![0]!["baslik"]!.GetValue<string>());
        Assert.Empty((await c.Al("/api/akis/kimya?tur=Rapor")).Basliklar());
        Assert.Single((await c.Al("/api/akis/kimya?tur=Rapor,Haber")).Basliklar());
    }

    [Theory]
    [InlineData("ogrencilerin"), InlineData("ÖĞRENCİ"), InlineData("çeviklik"), InlineData("ceviklik ogrenci"), InlineData("çevklik")]
    public async Task Arama_turkce_karakter_ek_ve_yazim_farkini_hosgorur(string q)
    {
        await o.Icerik("Öğrencilerin çeviklik eğitimi araştırıldı", "beden-egitimi");
        var s = await (await o.Ogretmen()).Al("/api/ara?q=" + Uri.EscapeDataString(q));
        Assert.Contains("Öğrencilerin çeviklik eğitimi araştırıldı", s.Basliklar());
    }

    [Fact]
    public async Task Kaydet_geri_al_ve_yayinda_olmayan_gorunmez()
    {
        var c = await o.Ogretmen();
        var i = await o.Icerik("Kaydedilecek haber");
        (await c.PutAsync($"/api/kayitlar/{i.Id}", null)).EnsureSuccessStatusCode();
        (await c.PutAsync($"/api/kayitlar/{i.Id}", null)).EnsureSuccessStatusCode();
        Assert.Single((await c.Al("/api/kayitlar")).AsArray());
        Assert.Empty((await (await o.Ogretmen()).Al("/api/kayitlar")).AsArray());
        (await c.DeleteAsync($"/api/kayitlar/{i.Id}")).EnsureSuccessStatusCode();
        Assert.Empty((await c.Al("/api/kayitlar")).AsArray());
        var t = await o.Icerik("Taslak", degistir: x => x.Durum = IcerikDurumu.OnayBekliyor);
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync($"/api/icerik/{t.Id}")).StatusCode);
    }

    [Fact]
    public async Task Kaynak_metin_disari_verilmez()
    {
        var i = await o.Icerik("Telifli kaynak", degistir: x => x.KaynakMetin = "GIZLI-KAYNAK-METIN");
        Assert.DoesNotContain("GIZLI-KAYNAK-METIN", await (await o.Ogretmen()).GetStringAsync($"/api/icerik/{i.Id}"));
    }

    [Fact]
    public async Task Uc_farkli_bildirim_icerigi_gizler()
    {
        var i = await o.Icerik("Hatalı haber");
        var ilk = await o.Ogretmen();
        await ilk.Gonder($"/api/icerik/{i.Id}/bildir", new { aciklama = "Sayı yanlış." });
        Assert.Equal(HttpStatusCode.Conflict, (await ilk.PostAsJsonAsync($"/api/icerik/{i.Id}/bildir", new { aciklama = "Yine ben." })).StatusCode);
        await (await o.Ogretmen()).Gonder($"/api/icerik/{i.Id}/bildir", new { aciklama = "Tarih yanlış." });
        Assert.Equal(HttpStatusCode.OK, (await ilk.GetAsync($"/api/icerik/{i.Id}")).StatusCode);
        await (await o.Ogretmen()).Gonder($"/api/icerik/{i.Id}/bildir", new { aciklama = "Kurum adı yanlış." });
        Assert.Equal(HttpStatusCode.NotFound, (await ilk.GetAsync($"/api/icerik/{i.Id}")).StatusCode);
    }

    [Fact]
    public async Task Yonetici_kaldirir_ve_geri_alir()
    {
        var (y, c) = (await o.Yonetici(), await o.Ogretmen());
        var i = await o.Icerik("Kaldırılacak haber");
        await y.Gonder($"/api/yonetim/icerikler/{i.Id}/durum", new { islem = "kaldir" });
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync($"/api/icerik/{i.Id}")).StatusCode);
        await y.Gonder($"/api/yonetim/icerikler/{i.Id}/durum", new { islem = "yayimla" });
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync($"/api/icerik/{i.Id}")).StatusCode);
    }

    [Fact]
    public async Task Pdf_elle_eklenir_sahte_dosya_reddedilir()
    {
        var y = await o.Yonetici();
        async Task<HttpResponseMessage> Yukle(byte[] v)
        {
            var f = new MultipartFormDataContent { { new StringContent("Rapor"), "tur" }, { new StringContent("Yüklenen rapor " + Guid.NewGuid()), "baslik" } };
            var d = new ByteArrayContent(v);
            d.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            f.Add(d, "pdf", "rapor.pdf");
            return await y.PostAsync("/api/yonetim/icerikler", f);
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await Yukle("<html>pdf degil</html>"u8.ToArray())).StatusCode);
        var p = new PdfDocumentBuilder();
        var (sayfa, yazi) = (p.AddPage(PageSize.A4), p.AddStandard14Font(Standard14Font.Helvetica));
        for (var n = 0; n < 40; n++) sayfa.AddText("Teachers report that reading skills improved during the year.", 10, new PdfPoint(40, 800 - n * 18), yazi);
        var r = await Yukle(p.Build());
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        var id = (await r.Content.ReadFromJsonAsync<Dictionary<string, Guid>>())!["id"];
        await o.Vt(async (db, _) => { var i = await db.Icerikler.SingleAsync(x => x.Id == id); Assert.NotNull(i.EkleyenId); Assert.Equal(IcerikDurumu.Kuyrukta, i.Durum); });
        Assert.Equal(HttpStatusCode.NotFound, (await (await o.Ogretmen()).GetAsync($"/api/icerik/{id}/pdf")).StatusCode);
    }

    [Fact]
    public async Task Ic_ag_adresi_kaynak_olamaz()
    {
        var y = await (await o.Yonetici()).PostAsJsonAsync("/api/yonetim/kaynaklar/dene", new { ad = "İç ağ", adres = "http://169.254.169.254/latest", tur = "Haber", toplayici = "Rss", dil = "tr", ulke = "Türkiye", taramaSaat = 1, etkin = true, branslar = Array.Empty<string>() });
        Assert.False(y.IsSuccessStatusCode);
    }
}
