using System.Security.Claims;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Amazon.Runtime;
using Amazon.S3;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OgretmenGundemi.Akis;
using OgretmenGundemi.ArkaPlan;
using OgretmenGundemi.Hat;
using OgretmenGundemi.Hat.YapayZeka;
using OgretmenGundemi.Hesap;
using OgretmenGundemi.Ortak;
using OgretmenGundemi.Sunumlar;
using OgretmenGundemi.Veri;
using OgretmenGundemi.Yonetim;

var kurucu = WebApplication.CreateBuilder(args);
var ayar = kurucu.Configuration;
var s = kurucu.Services;

// Aynı imaj iki görevle çalışır: "web" istekleri yanıtlar, "isci" arka plan işlerini yürütür, "hepsi" ikisini birden.
var gorev = ayar["Gorev"] ?? "hepsi";

s.AddDbContext<UygulamaDb>(o => o.UseNpgsql(ayar.GetConnectionString("Veritabani"), n => n.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));
s.AddDataProtection().SetApplicationName("ogretmen-gundemi").PersistKeysToDbContext<UygulamaDb>();
s.AddMemoryCache();
s.Configure<YapayZekaAyari>(ayar.GetSection("YapayZeka"));
s.Configure<EpostaAyari>(ayar.GetSection("Eposta"));
s.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
s.AddProblemDetails();
s.AddResponseCompression();

s.AddHttpClient(GuvenliHttp.Ad, h =>
{
    h.Timeout = TimeSpan.FromSeconds(60);
    h.DefaultRequestHeaders.UserAgent.ParseAdd(GuvenliHttp.Kimlik);
    h.DefaultRequestHeaders.Accept.ParseAdd("text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
    h.DefaultRequestHeaders.AcceptLanguage.ParseAdd("tr,en;q=0.8");
}).ConfigurePrimaryHttpMessageHandler(GuvenliHttp.Isleyici).RemoveAllLoggers();
s.AddHttpClient("yapayzeka", h => h.Timeout = TimeSpan.FromMinutes(4)).RemoveAllLoggers();
s.AddHttpClient("pdf", h => { h.BaseAddress = new Uri(ayar["Pdf:Adres"] ?? "http://localhost:3000"); h.Timeout = TimeSpan.FromMinutes(2); });

if (ayar["Depo:Tur"] == "S3")
{
    var s3 = new AmazonS3Client(new BasicAWSCredentials(ayar["Depo:Anahtar"], ayar["Depo:Gizli"]),
        new AmazonS3Config { ServiceURL = ayar["Depo:Adres"], ForcePathStyle = true, AuthenticationRegion = ayar["Depo:Bolge"] ?? "us-east-1" });
    s.AddSingleton<IDosyaDeposu>(new S3Depo(s3, ayar["Depo:Kova"] ?? throw new InvalidOperationException("Depo:Kova ayarı eksik.")));
}
else s.AddSingleton<IDosyaDeposu>(new YerelDepo(ayar["Depo:Klasor"] ?? "veri"));

s.AddScoped<AyarServisi>();
s.AddScoped<Toplayici>();
s.AddScoped<TamMetin>();
s.AddScoped<GorselServisi>();
s.AddScoped<TaramaServisi>();
s.AddScoped<Isleyici>();
s.AddScoped<SunumServisi>();
s.AddScoped<IEpostaGonderici, SmtpGonderici>();
s.AddScoped<IIcerikYazari>(p => p.GetRequiredService<IOptions<YapayZekaAyari>>().Value.Deneme ? new DenemeYazari() : ActivatorUtilities.CreateInstance<YapayZekaYazari>(p));

if (gorev is "isci" or "hepsi")
{
    s.AddHostedService<TaramaIsi>();
    s.AddHostedService<SunumIsi>();
    s.AddHostedService<PlanlamaIsi>();
    s.AddHostedService<TemizlikIsi>();
    for (var i = 0; i < ayar.GetValue("YapayZeka:Paralel", 3); i++)
    {
        var sira = i;
        s.AddSingleton<IHostedService>(p => ActivatorUtilities.CreateInstance<IslemeIsi>(p, sira));
    }
}

s.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.Name = "og-oturum";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.SecurePolicy = kurucu.Environment.IsProduction() ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
    o.ExpireTimeSpan = TimeSpan.FromDays(30);
    o.SlidingExpiration = true;
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
    o.Events.OnValidatePrincipal = Oturum.Denetle;
});
s.AddAuthorizationBuilder().AddPolicy(Oturum.YonetimIlkesi, p => p.RequireRole(nameof(Rol.Yonetici)).RequireClaim(Oturum.IkiAdim, "1"));

var hesapSiniri = ayar.GetValue("HizSiniri:Hesap", 30);
s.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.OnRejected = async (c, iptal) => await c.HttpContext.Response.WriteAsJsonAsync(new { title = "Çok sık istek gönderildi. Bir dakika sonra yeniden deneyin." }, iptal);
    o.AddPolicy("hesap", h => RateLimitPartition.GetFixedWindowLimiter(h.Connection.RemoteIpAddress?.ToString() ?? "",
        _ => new() { PermitLimit = hesapSiniri, Window = TimeSpan.FromMinutes(1) }));
    // Okuldaki öğretmenler aynı IP'yi paylaşır; genel sınır kişiye göre işler.
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(h => h.User.FindFirstValue(ClaimTypes.NameIdentifier) is { } id
        ? RateLimitPartition.GetFixedWindowLimiter(id, _ => new() { PermitLimit = 600, Window = TimeSpan.FromMinutes(1) })
        : RateLimitPartition.GetNoLimiter(""));
});

if (ayar.GetValue("Site:Vekil", false))
    s.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        o.KnownIPNetworks.Clear();
        o.KnownProxies.Clear();
    });

var app = kurucu.Build();
var yz = app.Services.GetRequiredService<IOptions<YapayZekaAyari>>().Value;
// Anahtarsız açılış, deneme içeriklerini yayından kaldırıp yerine yenisini koyamazdı; veritabanına dokunmadan durulur.
foreach (var ad in yz.Adimlar.Values.Select(x => x.Saglayici).Append(yz.Saglayici).Where(x => x?.ToLowerInvariant() is "claude" or "gemini").Distinct())
    if (string.IsNullOrWhiteSpace(yz.Bul(ad!).Anahtar)) throw new InvalidOperationException($"{ad} seçili ama anahtarı boş. .env dosyasında {ad!.ToUpperInvariant()}_ANAHTAR alanını doldurun.");
if (yz.Deneme && app.Environment.IsProduction()) throw new InvalidOperationException("Deneme modu canlı ortamda açılamaz. YapayZeka:Saglayici ayarını Gemini, Claude ya da Yerel yapın.");

if (ayar.GetValue("Site:Vekil", false)) app.UseForwardedHeaders();
app.UseExceptionHandler(new ExceptionHandlerOptions { StatusCodeSelector = h => h is BadHttpRequestException k ? k.StatusCode : 500 });
app.UseStatusCodePages();
if (app.Environment.IsProduction()) app.UseHsts();
app.UseResponseCompression();

app.Use(async (c, sonraki) =>
{
    var b = c.Response.Headers;
    b.XContentTypeOptions = "nosniff";
    b["Referrer-Policy"] = "strict-origin-when-cross-origin";
    b.ContentSecurityPolicy = "default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
    if (c.Request.Path.StartsWithSegments("/api")) b.CacheControl = "no-store";
    // Başka bir siteden gönderilen yazma istekleri reddedilir.
    if (!HttpMethods.IsGet(c.Request.Method) && !HttpMethods.IsHead(c.Request.Method)
        && c.Request.Headers.Origin.ToString() is { Length: > 0 } o && !(Uri.TryCreate(o, UriKind.Absolute, out var u) && u.Authority == c.Request.Host.Value))
    {
        c.Response.StatusCode = 403;
        return;
    }
    await sonraki();
});

app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    // Angular'ın adında özet bulunan dosyaları değişmez; index.html her seferinde sorulur.
    OnPrepareResponse = c => c.Context.Response.Headers.CacheControl =
        System.Text.RegularExpressions.Regex.IsMatch(c.File.Name, @"-[A-Za-z0-9_-]{8}\.\w+$") ? "public, max-age=31536000, immutable" : "no-cache",
});
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapGet("/saglik", async (UygulamaDb db) => await db.Database.CanConnectAsync() ? Results.Text("tamam") : Results.StatusCode(503));
var api = app.MapGroup("/api");
HesapUclari.Esle(api);
AkisUclari.Esle(api);
SunumUclari.Esle(api);
YonetimUclari.Esle(api);
api.MapFallback(() => Results.NotFound());
app.MapFallbackToFile("index.html", new StaticFileOptions { OnPrepareResponse = c => c.Context.Response.Headers.CacheControl = "no-cache" });

if (!EF.IsDesignTime) await Tohumlayici.Hazirla(app.Services, yz);
await app.RunAsync();

public partial class Program;
