using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OgretmenGundemi.Hesap;
using OgretmenGundemi.Ortak;
using OgretmenGundemi.Test;
using OgretmenGundemi.Veri;
using Testcontainers.PostgreSql;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Writer;

[assembly: AssemblyFixture(typeof(Ortam))]

namespace OgretmenGundemi.Test;

/// <summary>Gerçek PostgreSQL üzerinde çalışan uygulama. E-posta, PDF ve yapay zeka hizmetlerinin yerini sahteleri tutar.</summary>
public class Ortam : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Sifre = "test-ortami-sifresi";
    public const string YoneticiEposta = "yonetici@test.test";
    private readonly PostgreSqlContainer _vt = new PostgreSqlBuilder("postgres:17").Build();
    private readonly string _depo = Directory.CreateTempSubdirectory("og-test").FullName;
    private WebApplication _yz = null!;
    public SahteEposta Postalar { get; } = new();
    public SahtePdf Pdf { get; } = new();
    /// <summary>Sahte yapay zeka sunucusunun adresi ve sıradaki yanıtı.</summary>
    public string YzAdres { get; private set; } = "";
    public Func<string, JsonNode, (int Kod, JsonNode Govde)> YzYanit { get; set; } = (_, _) => (500, new JsonObject());

    public async ValueTask InitializeAsync()
    {
        await _vt.StartAsync();
        var k = WebApplication.CreateSlimBuilder();
        k.WebHost.UseUrls("http://127.0.0.1:0");
        _yz = k.Build();
        _yz.Run(async c =>
        {
            var (kod, govde) = YzYanit(c.Request.Path, (await JsonNode.ParseAsync(c.Request.Body))!);
            c.Response.StatusCode = kod;
            await c.Response.WriteAsJsonAsync(govde);
        });
        await _yz.StartAsync();
        YzAdres = _yz.Urls.First();
        _ = Server;
    }

    protected override void ConfigureWebHost(IWebHostBuilder b)
    {
        b.UseEnvironment("Development");
        foreach (var (a, d) in new Dictionary<string, string>
        {
            ["ConnectionStrings:Veritabani"] = _vt.GetConnectionString(), ["Gorev"] = "web", ["Depo:Tur"] = "Yerel", ["Depo:Klasor"] = _depo,
            ["Site:YoneticiEposta"] = YoneticiEposta, ["Site:Adres"] = "http://localhost", ["HizSiniri:Hesap"] = "100000",
            ["YapayZeka:Saglayici"] = "Gemini", ["YapayZeka:Gemini:Anahtar"] = "sahte", ["YapayZeka:Gemini:Adres"] = YzAdres,
        }) b.UseSetting(a, d);
        b.ConfigureTestServices(s =>
        {
            s.RemoveAll<IEpostaGonderici>();
            s.AddSingleton<IEpostaGonderici>(Postalar);
            s.AddHttpClient("pdf").ConfigurePrimaryHttpMessageHandler(() => Pdf);
        });
    }

    public async Task<T> Vt<T>(Func<UygulamaDb, IServiceProvider, Task<T>> is_)
    {
        await using var k = Services.CreateAsyncScope();
        return await is_(k.ServiceProvider.GetRequiredService<UygulamaDb>(), k.ServiceProvider);
    }
    public Task Vt(Func<UygulamaDb, IServiceProvider, Task> is_) => Vt(async (d, s) => { await is_(d, s); return 0; });

    public static string YeniEposta() => $"{Guid.NewGuid():N}@test.test";

    public static object KayitIstegi(string eposta, params string[] branslar) =>
        new { ad = "Ayşe Yılmaz", eposta, sifre = Sifre, il = "Ankara", branslar = branslar.Length > 0 ? branslar : ["turkce"], aydinlatma = true, acikRiza = true };

    /// <summary>Kayıt olmuş, e-postasını doğrulamış ve giriş yapmış öğretmen.</summary>
    public async Task<HttpClient> Ogretmen(string? eposta = null, params string[] branslar)
    {
        eposta ??= YeniEposta();
        var c = CreateClient();
        Assert.Equal(HttpStatusCode.Accepted, (await c.PostAsJsonAsync("/api/hesap/kayit", KayitIstegi(eposta, branslar))).StatusCode);
        (await c.PostAsJsonAsync("/api/hesap/dogrula", new { jeton = Postalar.Jeton(eposta) })).EnsureSuccessStatusCode();
        return c;
    }

    private static readonly SemaphoreSlim Sira = new(1);
    private HttpClient? _yonetici;
    public async Task<HttpClient> Yonetici()
    {
        await Sira.WaitAsync();
        try
        {
            if (_yonetici is not null) return _yonetici;
            var c = await Ogretmen(YoneticiEposta);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/yonetim/ozet")).StatusCode);
            var giz = (await c.Gonder("/api/hesap/iki-adim/kur"))["giz"]!.GetValue<string>();
            (await c.PostAsJsonAsync("/api/hesap/iki-adim/onayla", new { kod = Totp.Kod(giz, Totp.SimdikiAdim) })).EnsureSuccessStatusCode();
            return _yonetici = c;
        }
        finally { Sira.Release(); }
    }

    /// <summary>Veritabanına içerik ekler. Verilmezse yayında, branşa özel bir haberdir.</summary>
    public Task<Icerik> Icerik(string baslik, string brans = "turkce", Action<Icerik>? degistir = null, int puan = 90, Bolum bolum = Bolum.Alan) => Vt(async (db, _) =>
    {
        var adres = $"http://127.0.0.1:9/{Guid.NewGuid():N}";
        var b = db.Branslar.First(x => x.Kod == brans);
        var i = new Icerik
        {
            KaynakId = db.Kaynaklar.OrderBy(k => k.Id).First(k => k.Etkin && k.Ulke == "Türkiye").Id, OzgunAdres = adres, AdresAnahtari = adres, OzgunBaslik = baslik,
            BaslikAnahtari = Metin.BaslikAnahtari(baslik), OzgunDil = "tr", Tur = IcerikTuru.Haber, YayinTarihi = DateTime.UtcNow.AddHours(-3), YayinaAlinma = DateTime.UtcNow,
            Durum = IcerikDurumu.Yayinda, Baslik = baslik, Ozet = "Birinci cümle. İkinci cümle.", Ayrintilar = ["Bir.", "İki.", "Üç."], NedenOnemli = "Önem cümlesi.",
        };
        i.Branslar.Add(new IcerikBrans { BransId = b.Id, IlgiPuani = puan, Bolum = bolum });
        degistir?.Invoke(i);
        Hat.Isleyici.AramaMetniniYaz(i);
        db.Icerikler.Add(i);
        await db.SaveChangesAsync();
        return i;
    });

    async ValueTask IAsyncDisposable.DisposeAsync()
    {
        await _yz.DisposeAsync();
        await base.DisposeAsync();
        await _vt.DisposeAsync();
        Directory.Delete(_depo, true);
        GC.SuppressFinalize(this);
    }
}

public class SahteEposta : IEpostaGonderici
{
    private readonly ConcurrentQueue<(string Alici, string Konu, string? Baglanti)> _kutu = new();
    public Task Gonder(string alici, string konu, string metin, string? dugme = null, string? baglanti = null) { _kutu.Enqueue((alici, konu, baglanti)); return Task.CompletedTask; }
    public int Say(string alici) => _kutu.Count(x => x.Alici == alici);
    public string Jeton(string alici) => HttpUtility.ParseQueryString(new Uri(Bekle(alici)).Query)["jeton"]!;
    private string Bekle(string alici)
    {
        SpinWait.SpinUntil(() => _kutu.Any(x => x.Alici == alici), 5000);
        return _kutu.Last(x => x.Alici == alici).Baglanti!;
    }
}

public class SahtePdf : HttpMessageHandler
{
    public ConcurrentQueue<string> Istekler { get; } = new();
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage m, CancellationToken iptal)
    {
        var html = await m.Content!.ReadAsStringAsync(iptal);
        Istekler.Enqueue(html);
        var y = new PdfDocumentBuilder();
        for (var i = 0; i < html.Split("<section").Length - 1; i++) y.AddPage(PageSize.A4);
        return new(HttpStatusCode.OK) { Content = new ByteArrayContent(y.Build()) };
    }
}

public static class Uzanti
{
    public static async Task<JsonNode> Al(this HttpClient c, string yol) => JsonNode.Parse(await c.GetStringAsync(yol))!;
    public static async Task<JsonNode> Gonder(this HttpClient c, string yol, object? g = null)
    {
        var y = await c.PostAsJsonAsync(yol, g ?? new { });
        Assert.True(y.IsSuccessStatusCode, $"{yol}: {(int)y.StatusCode} {await y.Content.ReadAsStringAsync()}");
        var m = await y.Content.ReadAsStringAsync();
        return m == "" ? new JsonObject() : JsonNode.Parse(m)!;
    }
    public static List<string> Basliklar(this JsonNode n) => n["icerikler"]!.AsArray().Select(x => x!["baslik"]!.GetValue<string>()).ToList();
}
