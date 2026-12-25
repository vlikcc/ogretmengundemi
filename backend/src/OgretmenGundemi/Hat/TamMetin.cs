using System.Text;
using AngleSharp.Html.Parser;
using OgretmenGundemi.Ortak;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace OgretmenGundemi.Hat;

public record SayfaIcerigi(string Metin, string? Baslik, string? Gorsel, string? Pdf, int? SayfaSayisi, string? Dil, DateTime? Tarih, bool Kesildi = false);

/// <summary>Bir adresin tam metnini, paylaşım görselini ve varsa PDF'ini okur.</summary>
public class TamMetin(IHttpClientFactory httpFabrikasi)
{
    private HttpClient Http => httpFabrikasi.CreateClient(GuvenliHttp.Ad);

    public async Task<SayfaIcerigi> Oku(string adres, bool rapor, int sayfaSiniri, CancellationToken iptal)
    {
        var (govde, tur, son) = await Http.Indir(adres, 60_000_000, iptal);
        if (tur == "application/pdf" || govde.AsSpan().StartsWith("%PDF"u8)) return Pdf(govde, sayfaSiniri) with { Pdf = son.ToString() };
        var sayfa = Html(govde, son);
        if (!rapor || sayfa.Pdf is null) return sayfa;
        // Rapor sayfaları çoğu kez yalnızca tanıtım yazısıdır; asıl metin PDF'tedir.
        try
        {
            var (pdf, _, pdfAdresi) = await Http.Indir(sayfa.Pdf, 60_000_000, iptal);
            if (pdf.AsSpan().StartsWith("%PDF"u8))
            {
                var p = Pdf(pdf, sayfaSiniri);
                if (p.Metin.Length > sayfa.Metin.Length) return p with { Pdf = pdfAdresi.ToString(), Gorsel = sayfa.Gorsel, Tarih = sayfa.Tarih, Baslik = sayfa.Baslik };
            }
        }
        catch (HttpRequestException) { /* PDF açılmıyorsa sayfa metniyle yetin */ }
        return sayfa;
    }

    public static SayfaIcerigi Html(byte[] govde, Uri adres)
    {
        var belge = new HtmlParser().ParseDocument(new MemoryStream(govde));
        string? Meta(params string[] adlar) => adlar.Select(a => belge.QuerySelector($"meta[property='{a}'],meta[name='{a}'],meta[itemprop='{a}']")?.GetAttribute("content")?.Trim()).FirstOrDefault(v => !string.IsNullOrEmpty(v));
        var gorsel = Meta("og:image:secure_url", "og:image", "twitter:image", "twitter:image:src");
        gorsel = gorsel is not null && Uri.TryCreate(adres, gorsel, out var g) && Toplayici.GecerliGorsel(g.ToString()) ? g.ToString() : null;
        var pdf = belge.QuerySelectorAll("a[href]").Select(a => a.GetAttribute("href")!).FirstOrDefault(h => h.Split('?')[0].EndsWith(".pdf", StringComparison.OrdinalIgnoreCase));
        var makale = new SmartReader.Reader(adres.ToString(), belge.DocumentElement.OuterHtml).GetArticle();
        var metin = makale.Content is { Length: > 0 } ? Toplayici.HtmlMetni(makale.Content) : "";
        return new(metin, Meta("og:title") ?? belge.Title, gorsel,
            pdf is not null && Uri.TryCreate(adres, pdf, out var p) ? p.ToString() : null, null,
            belge.DocumentElement.GetAttribute("lang")?.Split('-', '_')[0].ToLowerInvariant(),
            Toplayici.TarihCoz(Meta("article:published_time", "datePublished", "date")));
    }

    public static SayfaIcerigi Pdf(byte[] veri, int sayfaSiniri)
    {
        using var pdf = PdfDocument.Open(veri);
        var b = new StringBuilder();
        foreach (var s in pdf.GetPages().Take(sayfaSiniri)) b.Append(ContentOrderTextExtractor.GetText(s)).Append('\n');
        var baslik = pdf.Information.Title;
        return new(Metin.Paragrafli(b.ToString()), string.IsNullOrWhiteSpace(baslik) ? null : baslik, null, null, pdf.NumberOfPages, null, null, pdf.NumberOfPages > sayfaSiniri);
    }
}
