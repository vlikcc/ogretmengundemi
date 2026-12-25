using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OgretmenGundemi.Hat;
using OgretmenGundemi.Hat.YapayZeka;
using OgretmenGundemi.Ortak;
using OgretmenGundemi.Sunumlar;
using OgretmenGundemi.Veri;

namespace OgretmenGundemi.ArkaPlan;

/// <summary>Hata alsa da durmayan döngü. Bir işin arızası ne diğer işleri ne web tarafını etkiler.</summary>
public abstract class Dongu(IServiceScopeFactory kapsamlar, ILogger gunluk) : BackgroundService
{
    protected IServiceScopeFactory Kapsamlar => kapsamlar;
    /// <summary>Bir tur çalışır, sonraki tura kadar beklenecek süreyi döndürür.</summary>
    protected abstract Task<TimeSpan> Tur(CancellationToken iptal);

    protected override async Task ExecuteAsync(CancellationToken iptal)
    {
        while (!iptal.IsCancellationRequested)
        {
            TimeSpan bekle;
            try { bekle = await Tur(iptal); }
            catch (OperationCanceledException) when (iptal.IsCancellationRequested) { return; }
            catch (HizmetHatasi h) { gunluk.LogWarning("{Mesaj}", h.Message); bekle = TimeSpan.FromMinutes(1); }
            catch (Exception h) { gunluk.LogError(h, "{Is} turu başarısız", GetType().Name); bekle = TimeSpan.FromSeconds(30); }
            try { if (bekle > TimeSpan.Zero) await Task.Delay(bekle, iptal); }
            catch (OperationCanceledException) { return; }
        }
    }
}

public class TaramaIsi(IServiceScopeFactory k, ILogger<TaramaIsi> g) : Dongu(k, g)
{
    protected override async Task<TimeSpan> Tur(CancellationToken iptal)
    {
        List<Kaynak> sirada;
        await using (var kapsam = Kapsamlar.CreateAsyncScope())
        {
            var db = kapsam.ServiceProvider.GetRequiredService<UygulamaDb>();
            // Seçilen kaynakların sırası hemen ileri alınır; birden çok işleyici aynı kaynağı taramaz.
            sirada = await db.Kaynaklar.FromSql($"""
                UPDATE "Kaynaklar" SET "SonrakiTarama" = now() + interval '10 minutes'
                WHERE "Id" IN (
                    SELECT "Id" FROM "Kaynaklar"
                    WHERE "Etkin" AND "Onayli" AND "Toplayici" <> 'Elle' AND ("SonrakiTarama" IS NULL OR "SonrakiTarama" <= now())
                    ORDER BY "SonrakiTarama" NULLS FIRST LIMIT 24 FOR UPDATE SKIP LOCKED)
                RETURNING *
                """).AsNoTracking().ToListAsync(iptal);
            // Aynı siteye art arda istek göndermemek için turda site başına en çok 3 kaynak taranır; kalanlar bir dakika sonraya kalır.
            var fazla = sirada.GroupBy(Sunucu).SelectMany(x => x.Skip(3)).Select(k => k.Id).ToList();
            if (fazla.Count > 0)
            {
                await db.Kaynaklar.Where(k => fazla.Contains(k.Id)).ExecuteUpdateAsync(s => s.SetProperty(k => k.SonrakiTarama, DateTime.UtcNow.AddMinutes(1)), iptal);
                sirada.RemoveAll(k => fazla.Contains(k.Id));
            }
        }
        await Parallel.ForEachAsync(sirada.GroupBy(Sunucu), new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = iptal }, async (grup, ip) =>
        {
            foreach (var (k, n) in grup.Select((k, n) => (k, n)))
            {
                if (n > 0) await Task.Delay(TimeSpan.FromSeconds(3), ip);
                await using var kapsam = Kapsamlar.CreateAsyncScope();
                try { await kapsam.ServiceProvider.GetRequiredService<TaramaServisi>().Tara(k.Id, ip); }
                catch (Exception h) when (!ip.IsCancellationRequested) { g.LogWarning(h, "Kaynak taranamadı: {Id}", k.Id); }
            }
        });
        return sirada.Count > 0 ? TimeSpan.Zero : TimeSpan.FromSeconds(30);
    }

    private static string Sunucu(Kaynak k) => Uri.TryCreate(k.Adres, UriKind.Absolute, out var u) ? u.Host : k.Adres;
}

public class IslemeIsi(IServiceScopeFactory k, ILogger<IslemeIsi> g, IOptions<YapayZekaAyari> yz, int sira) : Dongu(k, g)
{
    protected override async Task<TimeSpan> Tur(CancellationToken iptal)
    {
        if (yz.Value.Eksik() is { } eksik)
        {
            if (sira == 0) g.LogWarning("{Eksik}", eksik);
            return TimeSpan.FromMinutes(10);
        }
        await using var kapsam = Kapsamlar.CreateAsyncScope();
        var isleyici = kapsam.ServiceProvider.GetRequiredService<Isleyici>();
        if (await isleyici.SinirAsildi(iptal)) return TimeSpan.FromMinutes(5);
        if (await isleyici.Ayir(iptal) is not { } id) return TimeSpan.FromSeconds(15);
        await isleyici.Isle(id, iptal);
        return TimeSpan.Zero;
    }
}

public class SunumIsi(IServiceScopeFactory k, ILogger<SunumIsi> g) : Dongu(k, g)
{
    protected override async Task<TimeSpan> Tur(CancellationToken iptal)
    {
        await using var kapsam = Kapsamlar.CreateAsyncScope();
        var servis = kapsam.ServiceProvider.GetRequiredService<SunumServisi>();
        if (await servis.Ayir(iptal) is not { } id) return TimeSpan.FromSeconds(2);
        await servis.Uret(id, iptal);
        return TimeSpan.Zero;
    }
}

/// <summary>Her sabah 05.30'dan sonra hazır sunumları sıraya koyar; 07.00'den önce biter. Yeterli içerik sonradan çıkarsa gün içinde tamamlar.</summary>
public class PlanlamaIsi(IServiceScopeFactory k, ILogger<PlanlamaIsi> g, IConfiguration ayar) : Dongu(k, g)
{
    /// <summary>Türkiye saatiyle sunum hazırlığının başlangıcı; sunumlar 07.00'den önce hazır olmalı.</summary>
    private readonly TimeSpan Baslangic = ayar.GetValue<TimeSpan?>("Sunum:Baslangic") ?? new(5, 30, 0);

    protected override async Task<TimeSpan> Tur(CancellationToken iptal)
    {
        if (Zaman.Yerel(DateTime.UtcNow).TimeOfDay < Baslangic) return TimeSpan.FromMinutes(1);
        await using var kapsam = Kapsamlar.CreateAsyncScope();
        var db = kapsam.ServiceProvider.GetRequiredService<UygulamaDb>();
        var servis = kapsam.ServiceProvider.GetRequiredService<SunumServisi>();
        var bugun = Zaman.Bugun();
        foreach (var b in await db.Branslar.AsNoTracking().Where(b => b.Etkin).ToListAsync(iptal))
        {
            await servis.HaftalikPlanla(b, Zaman.HaftaBasi(bugun), iptal);
            await servis.GunlukPlanla(b, bugun, iptal);
        }
        return TimeSpan.FromMinutes(15);
    }
}

public class TemizlikIsi(IServiceScopeFactory k, ILogger<TemizlikIsi> g) : Dongu(k, g)
{
    protected override async Task<TimeSpan> Tur(CancellationToken iptal)
    {
        await using var kapsam = Kapsamlar.CreateAsyncScope();
        var db = kapsam.ServiceProvider.GetRequiredService<UygulamaDb>();
        var ayar = kapsam.ServiceProvider.GetRequiredService<AyarServisi>();
        var simdi = DateTime.UtcNow;
        // Kaynak metin yalnızca denetim için tutulur; telif gereği 30 gün sonra silinir.
        await db.Icerikler.Where(i => i.KaynakMetin != null && i.EklenmeTarihi < simdi.AddDays(-30) && i.Durum != IcerikDurumu.Kuyrukta && i.Durum != IcerikDurumu.Isleniyor)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.KaynakMetin, (string?)null), iptal);
        // Kuyrukta eskiyen haber gündem olmaktan çıkmıştır.
        var haber = simdi.AddDays(-await ayar.Tam("haberGunSiniri") - 3);
        await db.Icerikler.Where(i => i.Durum == IcerikDurumu.Kuyrukta && i.EkleyenId == null && i.Tur == IcerikTuru.Haber && i.EklenmeTarihi < haber)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Durum, IcerikDurumu.Reddedildi).SetProperty(i => i.DurumNotu, "Kuyrukta beklerken güncelliğini yitirdi."), iptal);
        await db.Jetonlar.Where(j => j.SonGecerlilik < simdi).ExecuteDeleteAsync(iptal);
        await db.Kullanicilar.Where(u => u.DogrulamaTarihi == null && u.KayitTarihi < simdi.AddDays(-7)).ExecuteDeleteAsync(iptal);
        await db.IslemKayitlari.Where(x => x.Tarih < simdi.AddDays(-180)).ExecuteDeleteAsync(iptal);
        return TimeSpan.FromHours(1);
    }
}
