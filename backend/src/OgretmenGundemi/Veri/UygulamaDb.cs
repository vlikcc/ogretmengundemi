using System.Text.Json;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace OgretmenGundemi.Veri;

public class UygulamaDb(DbContextOptions<UygulamaDb> secenekler) : DbContext(secenekler), IDataProtectionKeyContext
{
    public DbSet<Kullanici> Kullanicilar => Set<Kullanici>();
    public DbSet<KullaniciBrans> KullaniciBranslari => Set<KullaniciBrans>();
    public DbSet<Jeton> Jetonlar => Set<Jeton>();
    public DbSet<Brans> Branslar => Set<Brans>();
    public DbSet<Kaynak> Kaynaklar => Set<Kaynak>();
    public DbSet<Icerik> Icerikler => Set<Icerik>();
    public DbSet<IcerikBrans> IcerikBranslari => Set<IcerikBrans>();
    public DbSet<Etiket> Etiketler => Set<Etiket>();
    public DbSet<Kayit> Kayitlar => Set<Kayit>();
    public DbSet<Sunum> Sunumlar => Set<Sunum>();
    public DbSet<SunumIcerik> SunumIcerikleri => Set<SunumIcerik>();
    public DbSet<SunumIndirme> SunumIndirmeleri => Set<SunumIndirme>();
    public DbSet<HataBildirimi> HataBildirimleri => Set<HataBildirimi>();
    public DbSet<IslemKaydi> IslemKayitlari => Set<IslemKaydi>();
    public DbSet<Ayar> Ayarlar => Set<Ayar>();
    public DbSet<GunlukEtkinlik> GunlukEtkinlikler => Set<GunlukEtkinlik>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        // Tüm enum'lar okunabilir metin olarak saklanır.
        foreach (var tur in typeof(Rol).Assembly.GetTypes().Where(t => t.IsEnum && t.Namespace == typeof(Rol).Namespace))
            b.Properties(tur).HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasPostgresExtension("pg_trgm");

        b.Entity<Kullanici>(e =>
        {
            e.HasIndex(x => x.Eposta).IsUnique();
            e.HasIndex(x => new { x.HariciSaglayici, x.HariciKimlik }).IsUnique();
            e.HasMany(x => x.Branslar).WithOne().HasForeignKey(x => x.KullaniciId);
        });
        b.Entity<KullaniciBrans>().HasKey(x => new { x.KullaniciId, x.BransId });
        b.Entity<Jeton>().HasIndex(x => x.Ozet).IsUnique();
        b.Entity<Brans>().HasIndex(x => x.Kod).IsUnique();
        b.Entity<Kaynak>(e =>
        {
            e.HasIndex(x => x.Adres).IsUnique();
            e.HasIndex(x => x.SonrakiTarama);
        });

        b.Entity<Icerik>(e =>
        {
            e.HasOne(x => x.Kaynak).WithMany().OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.AdresAnahtari).IsUnique();
            e.HasIndex(x => x.BaslikAnahtari);
            e.HasIndex(x => new { x.Durum, x.YayinaAlinma });
            e.HasIndex(x => new { x.Durum, x.SonrakiDeneme });
            e.Property(x => x.BolumOzetleri).HasColumnType("jsonb").HasConversion(
                v => JsonSerializer.Serialize(v, JsonSerializerOptions.Web),
                v => JsonSerializer.Deserialize<List<BolumOzeti>>(v, JsonSerializerOptions.Web) ?? new(),
                new ValueComparer<List<BolumOzeti>>(
                    (x, y) => JsonSerializer.Serialize(x, JsonSerializerOptions.Web) == JsonSerializer.Serialize(y, JsonSerializerOptions.Web),
                    v => v.Count,
                    v => v.ToList()));
            e.Property(x => x.AramaVektoru).HasColumnType("tsvector")
                .HasComputedColumnSql("to_tsvector('turkish', \"AramaMetni\")", stored: true);
            e.HasIndex(x => x.AramaVektoru).HasMethod("gin");
            e.HasIndex(x => x.AramaMetni).HasMethod("gin").HasOperators("gin_trgm_ops");
            e.HasMany(x => x.Etiketler).WithMany().UsingEntity("IcerikEtiketleri");
        });
        b.Entity<IcerikBrans>(e =>
        {
            e.HasKey(x => new { x.IcerikId, x.BransId });
            e.HasIndex(x => new { x.BransId, x.Bolum });
            e.HasOne(x => x.Icerik).WithMany(x => x.Branslar).HasForeignKey(x => x.IcerikId);
        });
        b.Entity<Etiket>().HasIndex(x => x.Anahtar).IsUnique();

        b.Entity<Kayit>(e =>
        {
            e.HasKey(x => new { x.KullaniciId, x.IcerikId });
            e.HasOne<Kullanici>().WithMany().HasForeignKey(x => x.KullaniciId);
        });
        b.Entity<Sunum>(e =>
        {
            e.HasOne<Kullanici>().WithMany().HasForeignKey(x => x.SahibiId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Icerikler).WithOne().HasForeignKey(x => x.SunumId);
            e.HasIndex(x => new { x.BransId, x.Tur, x.Tarih }).IsUnique().HasFilter("\"SahibiId\" IS NULL");
            e.HasIndex(x => x.Durum);
        });
        b.Entity<SunumIcerik>().HasKey(x => new { x.SunumId, x.IcerikId });
        b.Entity<SunumIndirme>(e =>
        {
            e.HasOne<Kullanici>().WithMany().HasForeignKey(x => x.KullaniciId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.Tarih);
        });
        b.Entity<HataBildirimi>(e =>
        {
            e.HasOne<Kullanici>().WithMany().HasForeignKey(x => x.BildirenId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.Durum);
        });
        b.Entity<IslemKaydi>(e =>
        {
            e.HasIndex(x => x.Tarih);
            e.HasIndex(x => x.IcerikId);
            e.Property(x => x.MaliyetUsd).HasPrecision(12, 6);
        });
        b.Entity<Ayar>().HasKey(x => x.Anahtar);
        b.Entity<GunlukEtkinlik>(e =>
        {
            e.HasKey(x => new { x.KullaniciId, x.Gun });
            e.HasOne<Kullanici>().WithMany().HasForeignKey(x => x.KullaniciId);
        });
    }
}
