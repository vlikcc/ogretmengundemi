using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OgretmenGundemi.Hat;
using OgretmenGundemi.Hat.YapayZeka;
using OgretmenGundemi.Ortak;
using OgretmenGundemi.Veri;

namespace OgretmenGundemi.Test;

public class HatTestleri(Ortam o)
{
    private static readonly string Metin1 = string.Concat(Enumerable.Repeat("Araştırmaya 1.500 öğrenci katıldı ve okuma becerisi yüzde 20 arttı. ", 20));

    private static JsonNode Yanit(string sistem, bool hassas, bool uygun) => sistem.Contains("sınıflandırma")
        ? new JsonObject { ["egitimleIlgili"] = true, ["tur"] = "haber", ["yapayZekaIlgili"] = false, ["genel"] = false, ["branslar"] = new JsonArray(new JsonObject { ["kod"] = "tarih", ["puan"] = 80 }), ["etiketler"] = new JsonArray("Okuma Becerisi"), ["hassas"] = hassas, ["hassasNeden"] = hassas ? "Sendika haberi" : "", ["dil"] = "en" }
        : sistem.Contains("doğruluk denetçisisin")
            ? new JsonObject { ["uygun"] = uygun, ["sorunlar"] = uygun ? new JsonArray() : new JsonArray("Sayı kaynakta yok") }
            : new JsonObject { ["baslik"] = "Okuma becerisi arttı", ["ozet"] = "Araştırmaya 1.500 öğrenci katıldı.", ["ayrintilar"] = new JsonArray("Bir", "İki", "Üç"), ["nedenOnemli"] = "Önemli.", ["yayimlayanKurum"] = "", ["bolumler"] = new JsonArray() };

    private async Task<Icerik> Isle(string baslik, bool hassas = false, bool uygun = true, int kod = 200)
    {
        string? sonMesaj = null;
        o.YzYanit = (_, g) =>
        {
            sonMesaj = g.ToJsonString();
            var sistem = g["systemInstruction"]!["parts"]![0]!["text"]!.GetValue<string>();
            return (kod, new JsonObject
            {
                ["candidates"] = new JsonArray(new JsonObject { ["finishReason"] = "STOP", ["content"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = Yanit(sistem, hassas, uygun).ToJsonString() }) } }),
                ["usageMetadata"] = new JsonObject { ["promptTokenCount"] = 1000, ["candidatesTokenCount"] = 100 },
            });
        };
        var i = await o.Icerik(baslik, degistir: x => { x.Durum = IcerikDurumu.Isleniyor; x.KaynakMetin = Metin1; x.Baslik = null; x.YayinaAlinma = null; x.DenemeSayisi = 1; });
        try { await o.Vt((_, s) => s.GetRequiredService<Isleyici>().Isle(i.Id, default)); } catch (HizmetHatasi) { }
        Assert.DoesNotContain("@test.test", sonMesaj);
        return await o.Vt((db, _) => db.Icerikler.AsNoTracking().Include(x => x.Branslar).ThenInclude(b => b.Brans).Include(x => x.Etiketler).SingleAsync(x => x.Id == i.Id));
    }

    [Fact]
    public async Task Hat_bastan_sona()
    {
        var i = await Isle("Reading skills improve");
        Assert.Equal(IcerikDurumu.Yayinda, i.Durum);
        Assert.Equal("tarih", Assert.Single(i.Branslar).Brans.Kod);
        Assert.Equal("okuma-becerisi", Assert.Single(i.Etiketler).Anahtar);
        await o.Vt(async (db, _) => Assert.True((await db.IslemKayitlari.Where(k => k.IcerikId == i.Id).SumAsync(k => k.MaliyetUsd)) > 0));

        // Hassas konu ve hassas sözcük yayımlanmadan onaya düşer.
        i = await Isle("Teachers union news", hassas: true);
        Assert.Equal(IcerikDurumu.OnayBekliyor, i.Durum);
        Assert.Contains("Sendika", i.OnayNedeni);
        // Doğruluk denetiminden geçmeyen içerik yayımlanmaz.
        Assert.Equal(IcerikDurumu.Reddedildi, (await Isle("Wrong numbers", uygun: false)).Durum);
        // Hizmet kesintisi içeriği düşürmez.
        i = await Isle("Service is down", kod: 503);
        Assert.Equal((IcerikDurumu.Kuyrukta, 0), (i.Durum, i.DenemeSayisi));

        await Saglayicilar();
    }

    private async Task Saglayicilar()
    {
        var sema = new JsonObject { ["type"] = "object" };
        var istek = new YzIstek("sistem", "mesaj", sema, 500);
        var ayar = new SaglayiciAyari { Anahtar = "sahte", Adres = o.YzAdres };
        JsonNode? gelen = null; string? yol = null;

        o.YzYanit = (y, g) => { (yol, gelen) = (y, g); return (200, JsonNode.Parse("""{"id":"m","type":"message","role":"assistant","model":"claude-opus-5-6","content":[{"type":"text","text":"{\"a\":1}"}],"stop_reason":"end_turn","stop_sequence":null,"usage":{"input_tokens":10,"output_tokens":5}}""")!); };
        Assert.Equal(new YzYanit("{\"a\":1}", 10, 5), await new ClaudeSaglayici(ayar).Uret("claude-opus-5-6", istek, default));
        Assert.EndsWith("/v1/messages", yol);
        Assert.Equal("json_schema", gelen!["output_config"]!["format"]!["type"]!.GetValue<string>());
        o.YzYanit = (_, _) => (200, JsonNode.Parse("""{"id":"m","type":"message","role":"assistant","model":"claude-opus-5-6","content":[],"stop_reason":"refusal","stop_sequence":null,"usage":{"input_tokens":10,"output_tokens":0}}""")!);
        await Assert.ThrowsAsync<YapayZekaHatasi>(() => new ClaudeSaglayici(ayar).Uret("claude-opus-5-6", istek, default));

        using var http = new HttpClient();
        o.YzYanit = (y, _) => { yol = y; return (200, JsonNode.Parse("""{"choices":[{"finish_reason":"stop","message":{"content":"{}"}}],"usage":{"prompt_tokens":3,"completion_tokens":2}}""")!); };
        Assert.Equal(new YzYanit("{}", 3, 2), await new YerelSaglayici(http, ayar).Uret("m", istek, default));
        Assert.Equal("/v1/chat/completions", yol);
        o.YzYanit = (_, _) => (200, JsonNode.Parse("""{"candidates":[{"finishReason":"MAX_TOKENS","content":{"parts":[]}}],"usageMetadata":{}}""")!);
        await Assert.ThrowsAsync<YapayZekaHatasi>(() => new GeminiSaglayici(http, ayar).Uret("m", istek, default));
    }
}

public class BirimTestleri
{
    private static readonly Uri Site = new("https://ornek.test/feed");

    [Fact]
    public void Rss_ve_bozuk_xml_okunur()
    {
        static byte[] B(string s) => Encoding.UTF8.GetBytes(s);
        const string oge = "<item><title>Okuma &amp; yazma</title><link>https://ornek.test/a</link><pubDate>Fri, 25 Dec 2026 10:00:00 +0300</pubDate></item>";
        var a = Assert.Single(Toplayici.AkisOku(B($"<rss version=\"2.0\"><channel>{oge}</channel></rss>"), Site));
        Assert.Equal(("Okuma & yazma", new DateTime(2026, 12, 25, 7, 0, 0, DateTimeKind.Utc)), (a.Baslik, a.Tarih));
        Assert.Equal("https://ornek.test/a", Assert.Single(Toplayici.AkisOku(B($"<rss version=\"2.0\"><channel><description>bozuk & </b>{oge}</channel></rss>"), Site)).Adres);
    }

    [Theory]
    [InlineData("Araştırmaya 1.500 öğrenci katıldı", "1,500 students took part", 0)]
    [InlineData("Ortalama 3,5 puan arttı", "rose by 3.5 points", 0)]
    [InlineData("Yüzde 45 arttı", "rose by 54 percent", 1)]
    [InlineData("3 okul katıldı", "three schools", 0)]
    public void Kaynakta_olmayan_sayi_bulunur(string yazi, string kaynak, int beklenen) => Assert.Equal(beklenen, SayiDenetimi.Bulunamayanlar(yazi, kaynak).Count);

    [Theory]
    [InlineData("127.0.0.1", false), InlineData("10.1.2.3", false), InlineData("172.20.0.5", false), InlineData("192.168.1.1", false), InlineData("169.254.169.254", false)]
    [InlineData("::1", false), InlineData("::ffff:10.0.0.1", false), InlineData("fd00::1", false), InlineData("8.8.8.8", true)]
    public void Ic_ag_adresleri_engellenir(string ip, bool genel) => Assert.Equal(genel, GuvenliHttp.GenelAdres(IPAddress.Parse(ip)));

    [Fact]
    public void Basliklar_ve_tekrar_anahtari()
    {
        Assert.Equal("MEB ve TÜBİTAK İş Birliği Yaptı", Metin.BaslikDuzeni("MEB VE TÜBİTAK İŞ BİRLİĞİ YAPTI"));
        Assert.Equal("PISA sonuçları açıklandı", Metin.BaslikDuzeni("PISA sonuçları açıklandı"));
        Assert.Equal(Metin.AdresAnahtari("https://www.ornek.test/a/?utm_source=x"), Metin.AdresAnahtari("http://ornek.test/a"));
        Assert.True(Isleyici.SozcukGecer("Öğretmenler greve gitti: grev kararı", "grev"));
        Assert.False(Isleyici.SozcukGecer("Integrevasyon", "grev"));
    }
}
