using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using AngleSharp.Html.Parser;
using OgretmenGundemi.Ortak;
using OgretmenGundemi.Veri;

namespace OgretmenGundemi.Hat;

/// <summary>Bir kaynaktan bulunan, henüz işlenmemiş bağlantı.</summary>
public record Aday(string Baslik, string Adres, DateTime? Tarih)
{
    /// <summary>Akışın kendisi tam metni ya da çalışmanın özetini veriyorsa doludur; sayfa ayrıca açılmaz.</summary>
    public string? Metin { get; init; }
    public bool YalnizcaOzet { get; init; }
    public string? Kisa { get; init; }
    public string? Gorsel { get; init; }
    public string? Pdf { get; init; }
    public string? Kurum { get; init; }
    public string? Yayinci { get; init; }
    public string? Dil { get; init; }
    public string? IpucuBrans { get; init; }
}

public partial class Toplayici(IHttpClientFactory httpFabrikasi)
{
    private const int AkisSiniri = 20_000_000;
    private HttpClient Http => httpFabrikasi.CreateClient(GuvenliHttp.Ad);

    public Task<List<Aday>> Topla(Kaynak k, IReadOnlyList<Brans> branslar, CancellationToken iptal) => k.Toplayici switch
    {
        ToplayiciTuru.Rss => Rss(k.Adres, iptal),
        ToplayiciTuru.Sayfa => Sayfa(k, iptal),
        ToplayiciTuru.Eric => Eric(k, branslar, iptal),
        ToplayiciTuru.DergiPark => DergiPark(k, iptal),
        ToplayiciTuru.DunyaBankasi => DunyaBankasi(k, iptal),
        ToplayiciTuru.Arama => Arama(k, branslar, iptal),
        _ => Task.FromResult(new List<Aday>()),
    };

    private async Task<List<Aday>> Rss(string adres, CancellationToken iptal)
    {
        var (govde, _, son) = await Http.Indir(adres, AkisSiniri, iptal);
        return AkisOku(govde, son);
    }

    /// <summary>RSS 2.0, RSS 1.0 (RDF) ve Atom okur. arXiv'in arama arayüzü de Atom döndürür.</summary>
    public static List<Aday> AkisOku(byte[] govde, Uri adres)
    {
        XDocument x;
        try { x = XmlOku(govde); }
        catch (XmlException) { x = BozukAkisOku(govde); }
        var ogeler = x.Descendants().Where(e => e.Name.LocalName is "item" or "entry").Take(300).ToList();
        if (ogeler.Count == 0 && x.Root?.Name.LocalName is not ("rss" or "feed" or "RDF")) throw new FormatException("Akış okunamadı: geçerli RSS ya da Atom değil.");
        var arxiv = adres.Host.EndsWith("arxiv.org");
        var liste = new List<Aday>();
        foreach (var o in ogeler)
        {
            string? Al(params string[] adlar) => adlar.Select(a => o.Elements().FirstOrDefault(e => e.Name.LocalName == a && e.Name.NamespaceName != "http://search.yahoo.com/mrss/")?.Value.Trim()).FirstOrDefault(v => !string.IsNullOrEmpty(v));
            var bag = o.Elements().Where(e => e.Name.LocalName == "link" && e.Attribute("href") is not null)
                          .OrderBy(e => (string?)e.Attribute("rel") is null or "alternate" ? 0 : 1).Select(e => (string)e.Attribute("href")!).FirstOrDefault()
                      ?? o.Elements().Where(e => e.Name.LocalName == "link" && e.Name.NamespaceName != "http://www.w3.org/2005/Atom").Select(e => e.Value.Trim()).FirstOrDefault(v => v != "")
                      ?? Al("guid", "id");
            var baslik = Metin.Duz(Al("title"));
            if (baslik == "" || bag is null || !Uri.TryCreate(adres, bag, out var u) || u.Scheme is not ("http" or "https")) continue;
            var icerik = Al("encoded", "content");
            var kisa = Al("description", "summary");
            liste.Add(new Aday(baslik, u.ToString(), TarihCoz(Al("pubDate", "published", "date", "updated")))
            {
                Metin = arxiv ? Metin.Duz(kisa) : HtmlMetni(icerik) is { Length: >= 1500 } m ? m : null,
                YalnizcaOzet = arxiv,
                Kisa = Metin.Kes(Metin.Duz(kisa), 500),
                Gorsel = AkisGorseli(o, icerik ?? kisa),
                Pdf = arxiv ? o.Elements().FirstOrDefault(e => (string?)e.Attribute("title") == "pdf")?.Attribute("href")?.Value : null,
                Kurum = arxiv ? "arXiv" : null,
            });
        }
        return liste;
    }

    /// <summary>Bütünü bozuk olan akışlarda (eksik ad alanı, sona eklenmiş kod) öğeler tek tek okunur; okunamayan öğe atlanır.</summary>
    private static XDocument BozukAkisOku(byte[] govde)
    {
        var kok = new XElement("rss");
        foreach (Match m in Oge().Matches(Encoding.UTF8.GetString(govde)))
        {
            var ekler = OnEk().Matches(m.Value).Select(e => e.Groups[1].Value).Where(e => e is not ("xml" or "xmlns")).Distinct()
                .Select(e => $"xmlns:{e}=\"{(e == "media" ? "http://search.yahoo.com/mrss/" : "urn:" + e)}\"");
            try { kok.Add(XElement.Parse($"<k {string.Join(' ', ekler)}>{m.Value}</k>").Elements()); }
            catch (XmlException) { }
        }
        return kok.HasElements ? new XDocument(kok) : throw new FormatException("Akış okunamadı: geçerli RSS ya da Atom değil.");
    }

    private static XDocument XmlOku(byte[] govde)
    {
        var ayar = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, CheckCharacters = false };
        // Bazı akışların başında boşluk ya da BOM var; ilk '<' işaretinden başlat.
        var bas = Array.IndexOf(govde, (byte)'<');
        if (bas < 0) throw new XmlException("boş");
        using var okuyucu = XmlReader.Create(new MemoryStream(govde, bas, govde.Length - bas), ayar);
        return XDocument.Load(okuyucu);
    }

    private static string? AkisGorseli(XElement o, string? html)
    {
        var adaylar = o.Descendants().Where(e => e.Name.LocalName is "content" or "thumbnail" && e.Name.NamespaceName == "http://search.yahoo.com/mrss/"
                || e.Name.LocalName == "enclosure" && ((string?)e.Attribute("type") ?? "image/").StartsWith("image/"))
            .Select(e => (string?)e.Attribute("url"))
            .Concat(ImgSrc().Matches(html ?? "").Select(m => (string?)System.Net.WebUtility.HtmlDecode(m.Groups[1].Value)));
        return adaylar.FirstOrDefault(GecerliGorsel);
    }

    public static bool GecerliGorsel(string? u) =>
        u is not null && u.StartsWith("http", StringComparison.OrdinalIgnoreCase) && !GorselDisi().IsMatch(u);

    public static string HtmlMetni(string? html)
    {
        if (string.IsNullOrEmpty(html)) return "";
        var belge = new HtmlParser().ParseDocument(html);
        foreach (var e in belge.QuerySelectorAll("script,style,figure,iframe,noscript").ToList()) e.Remove();
        var b = new StringBuilder();
        foreach (var e in belge.QuerySelectorAll("p,li,h1,h2,h3,h4,blockquote"))
            if (e.QuerySelector("p,li") is null && e.TextContent.Trim() is { Length: > 0 } t) b.Append(t).Append('\n');
        return Metin.Paragrafli(b.Length > 200 ? b.ToString() : belge.Body?.TextContent);
    }

    public static DateTime? TarihCoz(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        s = DilimKisaltmasi().Replace(s.Trim(), m => m.Value switch { "EST" => "-0500", "EDT" => "-0400", "PST" => "-0800", "PDT" => "-0700", "CST" => "-0600", "CDT" => "-0500", _ => "+0000" });
        return DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d) ? d.UtcDateTime : null;
    }

    /// <summary>Akışı olmayan yayın sayfalarında desene uyan bağlantıları izler (rapor sayfaları, dergi sayıları).</summary>
    private async Task<List<Aday>> Sayfa(Kaynak k, CancellationToken iptal)
    {
        var (govde, _, son) = await Http.Indir(k.Adres, AkisSiniri, iptal);
        var liste = SayfaBaglantilari(Encoding.UTF8.GetString(govde), son, k.BaglantiDeseni);
        return liste.Count > 0 ? liste : throw new FormatException("Sayfada desene uyan bağlantı bulunamadı.");
    }

    public static List<Aday> SayfaBaglantilari(string html, Uri adres, string? desen)
    {
        var re = new Regex(string.IsNullOrEmpty(desen) ? "." : desen, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
        return new HtmlParser().ParseDocument(html).QuerySelectorAll("a[href]")
            .Select(a => (Metin: Metin.Duz(a.TextContent), Adres: Uri.TryCreate(adres, a.GetAttribute("href"), out var u) ? u : null))
            .Where(a => a.Adres is not null && a.Metin.Length >= 12 && re.IsMatch(a.Adres.GetLeftPart(UriPartial.Path)))
            .DistinctBy(a => a.Adres!.AbsoluteUri).Select(a => new Aday(a.Metin, a.Adres!.AbsoluteUri, null)).ToList();
    }

    private async Task<List<Aday>> Eric(Kaynak k, IReadOnlyList<Brans> branslar, CancellationToken iptal)
    {
        var liste = new List<Aday>();
        foreach (var b in branslar.Where(b => b.SorguEn != ""))
        {
            var sorgu = string.Join(" AND ", b.SorguEn.Split(' ').Take(3)) + $" AND publicationdateyear:{DateTime.UtcNow.Year}";
            var (govde, _, _) = await Http.Indir($"{k.Adres}?search={Uri.EscapeDataString(sorgu)}&format=json&rows=2&sort={Uri.EscapeDataString("dateadded desc")}&fields=id,title,description,publisher,source,dateadded,language", AkisSiniri, iptal);
            using var j = JsonDocument.Parse(govde);
            if (!j.RootElement.TryGetProperty("response", out var r)) continue;
            foreach (var d in r.GetProperty("docs").EnumerateArray())
            {
                string? Al(string ad) => d.TryGetProperty(ad, out var v) ? v.ValueKind == JsonValueKind.Array ? (v.GetArrayLength() > 0 ? v[0].ToString() : null) : v.ToString() : null;
                if (Al("id") is not { } id || Al("title") is not { } baslik || Al("description") is not { } ozet) continue;
                liste.Add(new Aday(Metin.Duz(baslik), $"https://eric.ed.gov/?id={id}", TarihCoz(Al("dateadded")))
                    { Metin = Metin.Duz(ozet), YalnizcaOzet = true, Kurum = Al("source") ?? Al("publisher")?.Split(". ")[0], IpucuBrans = b.Kod });
            }
        }
        return liste;
    }

    private async Task<List<Aday>> DergiPark(Kaynak k, CancellationToken iptal)
    {
        var baslangic = DateTime.UtcNow.AddDays(-180).ToString("yyyy-MM-dd");
        var (govde, _, _) = await Http.Indir($"{k.Adres}&verb=ListRecords&metadataPrefix=oai_dc&from={baslangic}", AkisSiniri, iptal);
        return OaiOku(govde);
    }

    public static List<Aday> OaiOku(byte[] govde)
    {
        XNamespace xml = "http://www.w3.org/XML/1998/namespace";
        return XmlOku(govde).Descendants().Where(e => e.Name.LocalName == "record").Select(kayit =>
        {
            var alanlar = kayit.Descendants().Where(e => e.Name.NamespaceName == "http://purl.org/dc/elements/1.1/").ToList();
            // Türkçe özet varsa o kullanılır; yoksa ilk dil.
            XElement? Sec(string ad) => alanlar.Where(e => e.Name.LocalName == ad && e.Value.Trim() != "")
                .OrderByDescending(e => ((string?)e.Attribute(xml + "lang"))?.StartsWith("tr") == true).FirstOrDefault();
            var ozet = Sec("description");
            var baslik = Sec("title");
            var baglar = alanlar.Where(e => e.Name.LocalName is "identifier" or "relation").Select(e => e.Value.Trim()).Where(v => v.StartsWith("http")).ToList();
            var sayfa = baglar.FirstOrDefault(v => v.Contains("dergipark") && !v.Contains("download")) ?? baglar.FirstOrDefault();
            if (ozet is null || baslik is null || sayfa is null) return null;
            return new Aday(Metin.Duz(baslik.Value), sayfa, TarihCoz(Sec("date")?.Value))
            {
                Metin = Metin.Duz(ozet.Value), YalnizcaOzet = true, Pdf = baglar.FirstOrDefault(v => v.Contains("download")),
                Kurum = Metin.Duz(alanlar.FirstOrDefault(e => e.Name.LocalName == "publisher")?.Value) is { Length: > 0 } y ? y : "DergiPark",
                Dil = ((string?)ozet.Attribute(xml + "lang"))?.Split('-')[0],
            };
        }).OfType<Aday>().ToList();
    }

    private async Task<List<Aday>> DunyaBankasi(Kaynak k, CancellationToken iptal)
    {
        var baslangic = DateTime.UtcNow.AddDays(-120).ToString("yyyy-MM-dd");
        var (govde, _, _) = await Http.Indir($"{k.Adres}?format=json&qterm=education&docty_exact=Report&lang_exact=English&strdate={baslangic}&rows=15&srt=docdt&order=desc&fl=docdt,pdfurl,txturl,display_title", AkisSiniri, iptal);
        using var j = JsonDocument.Parse(govde);
        return j.RootElement.GetProperty("documents").EnumerateObject().Select(p => p.Value)
            .Where(d => d.TryGetProperty("pdfurl", out _) && d.TryGetProperty("display_title", out _))
            .Select(d => new Aday(Metin.Duz(d.GetProperty("display_title").GetString()), d.GetProperty("pdfurl").GetString()!, TarihCoz(d.GetProperty("docdt").GetString()))
                { Pdf = d.GetProperty("pdfurl").GetString(), Kurum = "Dünya Bankası" }).ToList();
    }

    /// <summary>Yedek arama: çağıran yalnızca az içerik çıkan branşları verir.</summary>
    private async Task<List<Aday>> Arama(Kaynak k, IReadOnlyList<Brans> branslar, CancellationToken iptal)
    {
        var liste = new List<Aday>();
        foreach (var b in branslar)
            foreach (var sorgu in new[] { b.SorguTr, "yapay zeka " + b.SorguTr }.Where(s => b.SorguTr != ""))
            {
                var bulunan = await Rss($"{k.Adres}&q={Uri.EscapeDataString(sorgu)}", iptal);
                liste.AddRange(bulunan.Take(1).Select(a => a with { IpucuBrans = b.Kod }).Select(AramaSonucu));
            }
        return liste;
    }

    private static Aday AramaSonucu(Aday a)
    {
        var m = AramaHedefi().Match(a.Adres);
        var adres = m.Success ? Uri.UnescapeDataString(m.Groups[1].Value) : a.Adres;
        var sunucu = Uri.TryCreate(adres, UriKind.Absolute, out var u) ? u.Host : "";
        return a with { Adres = adres, Yayinci = sunucu.StartsWith("www.") ? sunucu[4..] : sunucu, Metin = null };
    }

    [GeneratedRegex(@"<(item|entry)[\s>].*?</\1>", RegexOptions.Singleline)] private static partial Regex Oge();
    [GeneratedRegex(@"[<\s/]([A-Za-z_][\w.-]*):[A-Za-z_]")] private static partial Regex OnEk();
    [GeneratedRegex("<img[^>]+src=[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase)] private static partial Regex ImgSrc();
    [GeneratedRegex(@"feedburner|gravatar|/emoji/|pixel|1x1|spacer|/avatar|\.svg(\?|$)", RegexOptions.IgnoreCase)] private static partial Regex GorselDisi();
    [GeneratedRegex(@"\b(EST|EDT|PST|PDT|CST|CDT|GMT|UTC|UT|Z)$")] private static partial Regex DilimKisaltmasi();
    [GeneratedRegex(@"[?&]url=([^&]+)")] private static partial Regex AramaHedefi();
}
