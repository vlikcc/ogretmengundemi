using NpgsqlTypes;

namespace OgretmenGundemi.Veri;

public enum Rol { Ogretmen, EkipUyesi, Yonetici }
public enum JetonTuru { EpostaDogrulama, SifreSifirlama }
public enum IcerikTuru { Haber, Makale, Dergi, AkademikCalisma, Rapor, EkipIcerigi }
public enum IcerikDurumu { Kuyrukta, Isleniyor, OnayBekliyor, Yayinda, Reddedildi, Gizlendi, Kaldirildi }
public enum ToplayiciTuru { Rss, Sayfa, Eric, DergiPark, DunyaBankasi, Arama, Elle }
public enum Bolum { Alan, YapayZeka }
public enum SunumTuru { Gunluk, Haftalik, Kisisel }
public enum SunumDurumu { Hazirlaniyor, Hazir, Hata }
public enum BildirimDurumu { Acik, Cozuldu, Reddedildi }

public class Kullanici
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Ad { get; set; }
    /// <summary>Küçük harfe çevrilmiş ve kırpılmış adres; tekildir.</summary>
    public required string Eposta { get; set; }
    /// <summary>Harici kimlikle (ileride MEBBİS) açılan hesaplarda boş olabilir.</summary>
    public string? SifreOzeti { get; set; }
    public required string Il { get; set; }
    public Rol Rol { get; set; }
    public DateTime KayitTarihi { get; set; } = DateTime.UtcNow;
    public DateTime? DogrulamaTarihi { get; set; }

    // HES-6: MEBBİS gibi harici kimlik sağlayıcılar için ayrılmış alanlar.
    public string? HariciSaglayici { get; set; }
    public string? HariciKimlik { get; set; }

    /// <summary>Şifre, rol ya da iki adım değişince yenilenir; eski oturumlar düşer.</summary>
    public string GuvenlikDamgasi { get; set; } = Guid.NewGuid().ToString("N");
    public int HataliGiris { get; set; }
    public DateTime? KilitBitis { get; set; }
    /// <summary>Veri koruma anahtarıyla şifrelenmiş TOTP gizi.</summary>
    public string? TotpGizi { get; set; }
    public bool TotpEtkin { get; set; }
    public long TotpSonAdim { get; set; }

    public required string AydinlatmaSurumu { get; set; }
    public DateTime AydinlatmaTarihi { get; set; } = DateTime.UtcNow;
    public DateTime AcikRizaTarihi { get; set; } = DateTime.UtcNow;

    public List<KullaniciBrans> Branslar { get; set; } = [];
}

public class KullaniciBrans
{
    public Guid KullaniciId { get; set; }
    public int BransId { get; set; }
    public Brans Brans { get; set; } = null!;
    public int Sira { get; set; }
}

public class Jeton
{
    public long Id { get; set; }
    public Guid KullaniciId { get; set; }
    public Kullanici Kullanici { get; set; } = null!;
    public JetonTuru Tur { get; set; }
    public required string Ozet { get; set; }
    public DateTime SonGecerlilik { get; set; }
}

public class Brans
{
    public int Id { get; set; }
    public required string Kod { get; set; }
    public required string Ad { get; set; }
    public List<string> AnahtarSozcukler { get; set; } = [];
    public string SorguTr { get; set; } = "";
    public string SorguEn { get; set; } = "";
    public bool Etkin { get; set; } = true;
    public int Sira { get; set; }
}

public class Kaynak
{
    public int Id { get; set; }
    public required string Ad { get; set; }
    public required string Adres { get; set; }
    public IcerikTuru Tur { get; set; }
    public ToplayiciTuru Toplayici { get; set; }
    public string Dil { get; set; } = "en";
    public string Ulke { get; set; } = "";
    public int TaramaSaat { get; set; } = 1;
    public DateTime? SonTarama { get; set; }
    public DateTime? SonrakiTarama { get; set; }
    public DateTime? SonIcerik { get; set; }
    public int HataSayisi { get; set; }
    public string? SonHata { get; set; }
    public bool Onayli { get; set; } = true;
    public bool Etkin { get; set; } = true;
    /// <summary>Eğitim dışı konuları da yayımlayan kaynak: yapay zekaya gitmeden önce anahtar sözcükle süzülür.</summary>
    public bool GenelYayin { get; set; }
    /// <summary>Kaynağın özellikle ilgilendirdiği branş kodları; sınıflandırmaya ipucu olarak verilir.</summary>
    public List<string> BransKodlari { get; set; } = [];
    /// <summary>Sayfa takibinde izlenecek bağlantıların düzenli ifadesi.</summary>
    public string? BaglantiDeseni { get; set; }
    public string? Koken { get; set; }
    public string? Notu { get; set; }
}

public class Icerik
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public int KaynakId { get; set; }
    public Kaynak Kaynak { get; set; } = null!;
    /// <summary>Arama ve elle eklemede gerçek yayıncının adı; boşsa kaynağın adı kullanılır.</summary>
    public string? YayinciAdi { get; set; }
    public required string OzgunAdres { get; set; }
    /// <summary>Sadeleştirilmiş adres; tekildir.</summary>
    public required string AdresAnahtari { get; set; }
    public required string OzgunBaslik { get; set; }
    public required string BaslikAnahtari { get; set; }
    public string OzgunDil { get; set; } = "en";
    public IcerikTuru Tur { get; set; }
    public DateTime? YayinTarihi { get; set; }
    public DateTime EklenmeTarihi { get; set; } = DateTime.UtcNow;
    public DateTime? YayinaAlinma { get; set; }

    public string? Baslik { get; set; }
    public string? Ozet { get; set; }
    public List<string> Ayrintilar { get; set; } = [];
    public string? NedenOnemli { get; set; }
    public List<BolumOzeti> BolumOzetleri { get; set; } = [];

    /// <summary>Yazım ve denetim için alınan kaynak metin. Yayımlanmaz, API'den dönmez, 30 gün sonra silinir.</summary>
    public string? KaynakMetin { get; set; }
    /// <summary>Metin çalışmanın yalnızca özet (abstract) bölümüyse doğrudur; içerik sayfasında belirtilir.</summary>
    public bool YalnizcaOzet { get; set; }
    /// <summary>Rapor sayfa sınırını aştığı için sonu okunmadı.</summary>
    public bool MetinKesildi { get; set; }
    public string? GorselKaynakAdresi { get; set; }
    public string? GorselDosyasi { get; set; }
    public string? PdfAdresi { get; set; }
    public int? SayfaSayisi { get; set; }
    public string? YayimlayanKurum { get; set; }

    public bool Hassas { get; set; }
    public string? OnayNedeni { get; set; }
    public IcerikDurumu Durum { get; set; } = IcerikDurumu.Kuyrukta;
    public string? DurumNotu { get; set; }
    public int DenemeSayisi { get; set; }
    public DateTime SonrakiDeneme { get; set; } = DateTime.UtcNow;
    /// <summary>Metni yazan sağlayıcı ve model; "Deneme" değeri yapay zeka kullanılmadığını gösterir.</summary>
    public string? Yazan { get; set; }
    public Guid? EkleyenId { get; set; }

    public string AramaMetni { get; set; } = "";
    public NpgsqlTsVector AramaVektoru { get; set; } = null!;

    public List<IcerikBrans> Branslar { get; set; } = [];
    public List<Etiket> Etiketler { get; set; } = [];
}

public class BolumOzeti
{
    public required string Baslik { get; set; }
    public required string Ozet { get; set; }
}

public class IcerikBrans
{
    public Guid IcerikId { get; set; }
    public Icerik Icerik { get; set; } = null!;
    public int BransId { get; set; }
    public Brans Brans { get; set; } = null!;
    /// <summary>0-100. 50 altı, içeriğin branşa özel değil genel olduğunu gösterir.</summary>
    public int IlgiPuani { get; set; }
    public Bolum Bolum { get; set; }
    public DateTime? OneCikarilma { get; set; }
}

public class Etiket
{
    public int Id { get; set; }
    public required string Ad { get; set; }
    public required string Anahtar { get; set; }
}

public class Kayit
{
    public Guid KullaniciId { get; set; }
    public Guid IcerikId { get; set; }
    public Icerik Icerik { get; set; } = null!;
    public DateTime KayitTarihi { get; set; } = DateTime.UtcNow;
}

public class Sunum
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public SunumTuru Tur { get; set; }
    public int? BransId { get; set; }
    public Brans? Brans { get; set; }
    public Guid? SahibiId { get; set; }
    public required string Baslik { get; set; }
    /// <summary>Günlükte gün, haftalıkta haftanın pazartesisi, kişiselde oluşturma günü.</summary>
    public DateOnly Tarih { get; set; }
    public DateTime OlusturmaTarihi { get; set; } = DateTime.UtcNow;
    public SunumDurumu Durum { get; set; }
    public string? Hata { get; set; }
    public string? Dosya { get; set; }
    public int SayfaSayisi { get; set; }
    public int DenemeSayisi { get; set; }
    public List<SunumIcerik> Icerikler { get; set; } = [];
}

public class SunumIcerik
{
    public Guid SunumId { get; set; }
    public Guid IcerikId { get; set; }
    public Icerik Icerik { get; set; } = null!;
    public int Sira { get; set; }
    public Bolum Bolum { get; set; }
}

public class SunumIndirme
{
    public long Id { get; set; }
    public Guid SunumId { get; set; }
    public Guid? KullaniciId { get; set; }
    public DateTime Tarih { get; set; } = DateTime.UtcNow;
}

public class HataBildirimi
{
    public int Id { get; set; }
    public Guid IcerikId { get; set; }
    public Icerik Icerik { get; set; } = null!;
    public Guid? BildirenId { get; set; }
    public required string Aciklama { get; set; }
    public BildirimDurumu Durum { get; set; }
    public DateTime Tarih { get; set; } = DateTime.UtcNow;
    public DateTime? KapanmaTarihi { get; set; }
}

public class IslemKaydi
{
    public long Id { get; set; }
    public required string Adim { get; set; }
    public Guid? IcerikId { get; set; }
    public int? KaynakId { get; set; }
    public DateTime Tarih { get; set; } = DateTime.UtcNow;
    public int SureMs { get; set; }
    public string? Model { get; set; }
    public int GirdiToken { get; set; }
    public int CiktiToken { get; set; }
    public decimal MaliyetUsd { get; set; }
    public bool Basarili { get; set; }
    public string? Sonuc { get; set; }
}

public class Ayar
{
    public required string Anahtar { get; set; }
    public required string Deger { get; set; }
}

/// <summary>Kullanıcının bir günde siteye girişi ve açtığı içerik sayısı; yalnızca toplu istatistik için.</summary>
public class GunlukEtkinlik
{
    public Guid KullaniciId { get; set; }
    public DateOnly Gun { get; set; }
    public int AcilanIcerik { get; set; }
}
