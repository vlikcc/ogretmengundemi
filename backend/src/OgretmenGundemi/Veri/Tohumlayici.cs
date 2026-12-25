using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using OgretmenGundemi.Hat.YapayZeka;

namespace OgretmenGundemi.Veri;

/// <summary>Göçleri uygular; branş ve kaynak listesini ilk kurulumda yükler.</summary>
public static class Tohumlayici
{
    /// <summary>Tohum/*.json dosyalarına yeni satır eklenince artırılır; yalnızca eksikler eklenir, paneldeki düzenlemeler korunur.</summary>
    private const int Surum = 1;

    private record BransTohumu(string Kod, string Ad, string SorguEn, string SorguTr, List<string> Anahtarlar);
    private record KaynakTohumu(string Ad, string Adres, IcerikTuru Tur, ToplayiciTuru Toplayici, string Dil, string Ulke, int TaramaSaat, bool Etkin, bool GenelYayin, List<string>? Branslar, string? BaglantiDeseni, string? Koken, string? Notu);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public static async Task Hazirla(IServiceProvider servisler, YapayZekaAyari yz)
    {
        await using var kapsam = servisler.CreateAsyncScope();
        var db = kapsam.ServiceProvider.GetRequiredService<UygulamaDb>();
        await db.Database.MigrateAsync();
        await using var islem = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(717171)");
        var kayit = await db.Ayarlar.FindAsync("tohumSurumu");
        if (kayit is null || int.Parse(kayit.Deger) < Surum)
        {
            var kodlar = await db.Branslar.Select(b => b.Kod).ToListAsync();
            foreach (var (b, n) in Oku<BransTohumu>("branslar.json").Select((b, n) => (b, n)).Where(x => !kodlar.Contains(x.b.Kod)))
                db.Branslar.Add(new Brans { Kod = b.Kod, Ad = b.Ad, SorguEn = b.SorguEn, SorguTr = b.SorguTr, AnahtarSozcukler = b.Anahtarlar, Sira = n });
            var adresler = await db.Kaynaklar.Select(k => k.Adres).ToListAsync();
            foreach (var k in Oku<KaynakTohumu>("kaynaklar.json").Where(k => !adresler.Contains(k.Adres)))
                db.Kaynaklar.Add(new Kaynak
                {
                    Ad = k.Ad, Adres = k.Adres, Tur = k.Tur, Toplayici = k.Toplayici, Dil = k.Dil, Ulke = k.Ulke, TaramaSaat = k.TaramaSaat, Etkin = k.Etkin, GenelYayin = k.GenelYayin,
                    BransKodlari = k.Branslar ?? [], BaglantiDeseni = k.BaglantiDeseni, Koken = k.Koken, Notu = k.Notu,
                });
            if (!await db.Kaynaklar.AnyAsync(k => k.Toplayici == ToplayiciTuru.Elle) && !db.Kaynaklar.Local.Any(k => k.Toplayici == ToplayiciTuru.Elle))
                db.Kaynaklar.Add(new Kaynak { Ad = "Öğretmen Gündemi ekibi", Adres = "elle", Tur = IcerikTuru.EkipIcerigi, Toplayici = ToplayiciTuru.Elle, Dil = "tr" });
            if (kayit is null) db.Ayarlar.Add(new Ayar { Anahtar = "tohumSurumu", Deger = Surum.ToString() }); else kayit.Deger = Surum.ToString();
            await db.SaveChangesAsync();
        }
        // Gerçek sağlayıcı bağlanınca deneme modunda hazırlananlar yayından çekilip yeniden yazılır.
        if (!yz.Deneme && yz.Eksik() is null)
        {
            await db.Sunumlar.Where(s => s.Icerikler.Any(x => x.Icerik.Yazan == DenemeYazari.Imza)).ExecuteDeleteAsync();
            await db.Icerikler.Where(i => i.Yazan == DenemeYazari.Imza).ExecuteUpdateAsync(s => s
                .SetProperty(i => i.Durum, IcerikDurumu.Kuyrukta).SetProperty(i => i.DenemeSayisi, 0).SetProperty(i => i.SonrakiDeneme, DateTime.UtcNow)
                .SetProperty(i => i.YayinaAlinma, (DateTime?)null).SetProperty(i => i.DurumNotu, (string?)null).SetProperty(i => i.Yazan, (string?)null));
        }
        await islem.CommitAsync();
    }

    private static List<T> Oku<T>(string dosya) =>
        JsonSerializer.Deserialize<List<T>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Tohum", dosya)), Json)!;
}
