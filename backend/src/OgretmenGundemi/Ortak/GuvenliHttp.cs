using System.Net;
using System.Net.Sockets;

namespace OgretmenGundemi.Ortak;

/// <summary>
/// Dış kaynakları okuyan HTTP istemcisi. Adresler akışlardan ve yönetim panelinden geldiği için
/// iç ağa (veritabanı, Gotenberg, bulut üstveri servisi) giden bağlantılar soket düzeyinde engellenir.
/// </summary>
public static class GuvenliHttp
{
    public const string Ad = "kaynak";
    public const string Kimlik = "Mozilla/5.0 (compatible; OgretmenGundemi/1.0)";

    public static SocketsHttpHandler Isleyici() => new()
    {
        AutomaticDecompression = DecompressionMethods.All,
        AllowAutoRedirect = true,
        MaxAutomaticRedirections = 6,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        ConnectTimeout = TimeSpan.FromSeconds(10),
        UseCookies = false,
        ConnectCallback = async (baglam, iptal) =>
        {
            var adresler = await Dns.GetHostAddressesAsync(baglam.DnsEndPoint.Host, iptal);
            var acik = adresler.Where(GenelAdres).ToArray();
            if (acik.Length == 0) throw new HttpRequestException($"İzin verilmeyen adres: {baglam.DnsEndPoint.Host}");
            var soket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await soket.ConnectAsync(acik, baglam.DnsEndPoint.Port, iptal);
                return new NetworkStream(soket, ownsSocket: true);
            }
            catch { soket.Dispose(); throw; }
        },
    };

    public static bool GenelAdres(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (IPAddress.IsLoopback(ip)) return false;
        var b = ip.GetAddressBytes();
        if (ip.AddressFamily == AddressFamily.InterNetwork)
            return !(b[0] is 0 or 10 or 127 || b[0] >= 224 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168)
                || (b[0] == 169 && b[1] == 254) || (b[0] == 100 && b[1] is >= 64 and <= 127));
        return !(ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6UniqueLocal || ip.IsIPv6Multicast || ip.Equals(IPAddress.IPv6Any)
            || (b[0] == 0x00 && b[1] == 0x64 && b[2] == 0xff && b[3] == 0x9b));
    }

    /// <summary>Gövdeyi en fazla <paramref name="sinir"/> bayt okur; büyükse hata verir.</summary>
    public static async Task<(byte[] Govde, string? Tur, Uri Adres)> Indir(this HttpClient http, string adres, int sinir, CancellationToken iptal)
    {
        if (!Uri.TryCreate(adres, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https"))
            throw new HttpRequestException("Geçersiz adres.");
        using var yanit = await http.GetAsync(u, HttpCompletionOption.ResponseHeadersRead, iptal);
        if (!yanit.IsSuccessStatusCode) throw new HttpRequestException($"Kaynak {(int)yanit.StatusCode} yanıtı verdi.", null, yanit.StatusCode);
        if (yanit.Content.Headers.ContentLength > sinir) throw new HttpRequestException("Dosya çok büyük.");
        await using var akis = await yanit.Content.ReadAsStreamAsync(iptal);
        using var bellek = new MemoryStream();
        var tampon = new byte[81920];
        int n;
        while ((n = await akis.ReadAsync(tampon, iptal)) > 0)
        {
            if (bellek.Length + n > sinir) throw new HttpRequestException("Dosya çok büyük.");
            bellek.Write(tampon, 0, n);
        }
        return (bellek.ToArray(), yanit.Content.Headers.ContentType?.MediaType, yanit.RequestMessage!.RequestUri!);
    }
}
