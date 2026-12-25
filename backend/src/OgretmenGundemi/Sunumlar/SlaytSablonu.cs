using System.Globalization;
using System.Text;
using OgretmenGundemi.Ortak;
using OgretmenGundemi.Veri;
using static System.Net.WebUtility;

namespace OgretmenGundemi.Sunumlar;

public record Slayt(Bolum Bolum, string Baslik, string Ozet, IReadOnlyList<string> Ayrintilar, string NedenOnemli, string Kaynak, DateTime? Tarih, string Adres, string? GorselDosyasi);

/// <summary>Prototipteki 16:9 slayt tasarımı. Gotenberg bu HTML'i PDF'e çevirir.</summary>
public static class SlaytSablonu
{
    private const string Css = """
        @page { size: 1280px 720px; margin: 0; }
        * { box-sizing: border-box; }
        html, body { margin: 0; padding: 0; }
        body { font-family: 'Liberation Sans', 'DejaVu Sans', Arial, sans-serif; color: #1c2430; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
        .slayt { width: 1280px; height: 720px; position: relative; overflow: hidden; display: flex; background: #fff; break-after: page; }
        .slayt:last-child { break-after: auto; }
        .no { position: absolute; right: 40px; bottom: 26px; font-size: 13px; color: #5b6573; }
        .ust { font-size: 15px; font-weight: bold; color: #12335f; }
        .yz .ust { color: #a3480f; }
        a { color: inherit; }
        .kapak { background: #12335f; color: #fff; flex-direction: column; justify-content: flex-end; padding: 0 90px 84px; }
        .kapak .marka { position: absolute; left: 90px; top: 64px; font-size: 22px; font-weight: bold; }
        .kapak h1 { font-size: 76px; line-height: 1.04; margin: 0; letter-spacing: -1.5px; max-width: 1000px; }
        .kapak h2 { font-size: 32px; font-weight: normal; margin: 20px 0 0; color: #d7e1ef; }
        .kapak p { font-size: 20px; margin: 44px 0 0; padding-top: 22px; border-top: 1px solid #4a6891; color: #d7e1ef; }
        .metin { flex: 1; min-width: 0; height: 720px; display: flex; flex-direction: column; padding: 56px 64px 60px; font-size: 24px; }
        .metin h3 { font-size: 1.7em; line-height: 1.16; margin: 14px 0 22px; letter-spacing: -.5px; }
        .metin p { margin: 0; line-height: 1.45; }
        .onem { margin-top: 1em; padding-top: .9em; border-top: 2px solid #12335f; font-size: .9em; }
        .yz .onem { border-top-color: #a3480f; }
        .onem b { display: block; font-size: .8em; color: #12335f; margin-bottom: .25em; }
        .yz .onem b { color: #a3480f; }
        .metin ul { margin: 0; padding: 0; list-style: none; }
        .metin li { line-height: 1.42; padding: .62em 0; border-top: 1px solid #d5dae1; }
        .metin li:first-child { border-top: 0; padding-top: 0; }
        .ikinci .metin { padding-left: 90px; padding-right: 90px; }
        .ikinci h3 { font-size: 1.25em; color: #3a4656; font-weight: bold; }
        .kunye { margin-top: auto; padding-top: 16px; font-size: 14.5px; color: #4b5563; }
        .kunye a { color: #12335f; font-weight: bold; }
        .gorsel { width: 480px; flex: none; position: relative; margin: 0; background: #e8ecf1; }
        .gorsel img { width: 100%; height: 100%; object-fit: cover; display: block; }
        .gorsel figcaption { position: absolute; left: 0; right: 0; bottom: 0; padding: 7px 14px; font-size: 12px; color: #fff; background: rgba(0,0,0,.65); }
        .kaynaklar { flex-direction: column; padding: 56px 90px; }
        .kaynaklar h2 { font-size: 40px; margin: 0 0 24px; }
        .kaynaklar ol { margin: 0; padding: 0 0 0 34px; }
        .kaynaklar li { font-size: 16px; line-height: 1.35; padding: 6px 0; overflow: hidden; white-space: nowrap; text-overflow: ellipsis; }
        .kaynaklar li a { color: #12335f; }
        .kaynaklar .not { position: absolute; left: 90px; right: 160px; bottom: 26px; font-size: 13px; line-height: 1.45; color: #4b5563; }
        """;

    // Uzun metni sayfaya sığana kadar küçültür.
    private const string Sigdir = "document.querySelectorAll('.metin').forEach(function(m){var f=24;while(m.scrollHeight>m.clientHeight+1&&f>13){f-=.5;m.style.fontSize=f+'px'}})";

    public static string Html(string baslik, string altBaslik, string donem, IReadOnlyList<Slayt> haberler, bool deneme)
    {
        var sayfa = new List<string>
        {
            $"""<section class="slayt kapak"><div class="marka">Öğretmen Gündemi</div><h1>{E(baslik)}</h1><h2>{E(altBaslik)}</h2><p>{E(donem)} · {haberler.Count} içerik</p></section>""",
        };
        foreach (var h in haberler)
        {
            var sinif = h.Bolum == Bolum.YapayZeka ? "yz" : "alan";
            var ust = h.Bolum == Bolum.YapayZeka ? "Alanınızda yapay zeka" : "Alanınızdan";
            var kunye = $"""<div class="kunye">Kaynak: {E(h.Kaynak)}{(h.Tarih is { } t ? " · " + Zaman.Yerel(t).ToString("d MMMM yyyy", Metin.Turkce) : "")} · <a href="{E(h.Adres)}">Kaynağın tamamı</a></div>""";
            var gorsel = h.GorselDosyasi is null ? "" : $"""<figure class="gorsel"><img src="{E(h.GorselDosyasi)}" alt=""><figcaption>Görsel: {E(h.Kaynak)}</figcaption></figure>""";
            sayfa.Add($"""<section class="slayt {sinif}"><div class="metin"><div class="ust">{ust}</div><h3>{E(h.Baslik)}</h3><p>{E(h.Ozet)}</p><div class="onem"><b>Neden önemli</b>{E(h.NedenOnemli)}</div>{kunye}</div>{gorsel}</section>""");
            sayfa.Add($"""<section class="slayt ikinci {sinif}"><div class="metin"><div class="ust">Ayrıntılar</div><h3>{E(h.Baslik)}</h3><ul>{string.Concat(h.Ayrintilar.Select(a => $"<li>{E(a)}</li>"))}</ul>{kunye}</div></section>""");
        }
        const int listeBoyu = 12;
        for (var i = 0; i < haberler.Count; i += listeBoyu)
            sayfa.Add($"""
                <section class="slayt kaynaklar"><h2>Kaynaklar</h2><ol start="{i + 1}">{string.Concat(haberler.Skip(i).Take(listeBoyu).Select(h => $"<li>{E(h.Kaynak)}: <a href=\"{E(h.Adres)}\">{E(h.Baslik)}</a></li>"))}</ol>
                <div class="not">{(deneme ? "Deneme modunda, yapay zeka kullanılmadan hazırlanmıştır." : "Özetler yapay zeka ile hazırlanmıştır.")} Ayrıntı ve doğrulama için kaynak bağlantılarını kullanın. Görseller ilgili kaynağa aittir.</div></section>
                """);

        var b = new StringBuilder($"<!DOCTYPE html><html lang=\"tr\"><head><meta charset=\"utf-8\"><title>{E(baslik)} – {E(altBaslik)}</title><style>{Css}</style></head><body>");
        for (var n = 0; n < sayfa.Count; n++)
            b.Append(n == 0 ? sayfa[n] : sayfa[n].Replace("</section>", $"<div class=\"no\">{n + 1} / {sayfa.Count}</div></section>"));
        return b.Append("<script>").Append(Sigdir).Append("</script></body></html>").ToString();
    }

    private static string E(string s) => HtmlEncode(s);
}
