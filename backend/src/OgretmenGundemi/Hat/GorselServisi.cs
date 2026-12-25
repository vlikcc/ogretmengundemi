using OgretmenGundemi.Ortak;
using SkiaSharp;

namespace OgretmenGundemi.Hat;

/// <summary>
/// Haber görselini indirip küçültür. Öğretmenin tarayıcısı yayıncı sitesine bağlanmaz: sayfa hızlı açılır
/// ve kimin neyi okuduğu üçüncü taraflara sızmaz.
/// </summary>
public class GorselServisi(IHttpClientFactory httpFabrikasi, IDosyaDeposu depo)
{
    public async Task<string?> Indir(Guid icerikId, string adres, CancellationToken iptal)
    {
        try
        {
            var (veri, _, _) = await httpFabrikasi.CreateClient(GuvenliHttp.Ad).Indir(adres, 15_000_000, iptal);
            if (Kucult(veri) is not { } kucuk) return null;
            var yol = $"gorsel/{icerikId:N}.webp";
            await depo.Yaz(yol, kucuk, "image/webp", iptal);
            return yol;
        }
        catch (Exception h) when (h is HttpRequestException or IOException || h is OperationCanceledException && !iptal.IsCancellationRequested) { return null; }
    }

    public static byte[]? Kucult(byte[] veri, int genislik = 960)
    {
        using var kod = SKCodec.Create(new MemoryStream(veri));
        // Site logosu ve izleme pikseli gibi küçük görseller haber görseli sayılmaz.
        if (kod is null || kod.Info.Width < 240 || kod.Info.Height < 135 || (long)kod.Info.Width * kod.Info.Height > 60_000_000) return null;
        using var asil = SKBitmap.Decode(veri);
        if (asil is null) return null;
        var oran = Math.Min(1f, (float)genislik / asil.Width);
        using var yeni = asil.Resize(new SKImageInfo((int)(asil.Width * oran), Math.Max(1, (int)(asil.Height * oran))), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        using var resim = SKImage.FromBitmap(yeni ?? asil);
        using var cikti = resim.Encode(SKEncodedImageFormat.Webp, 76);
        return cikti?.ToArray();
    }
}
