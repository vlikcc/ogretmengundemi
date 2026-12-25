using System.Net;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace OgretmenGundemi.Hesap;

public class EpostaAyari
{
    public string Sunucu { get; set; } = "";
    public int Port { get; set; } = 587;
    public string? Kullanici { get; set; }
    public string? Sifre { get; set; }
    public bool Tls { get; set; } = true;
    public string GonderenAdres { get; set; } = "";
    public string GonderenAd { get; set; } = "Öğretmen Gündemi";
}

public interface IEpostaGonderici
{
    Task Gonder(string alici, string konu, string metin, string? dugme = null, string? baglanti = null);
}

public class SmtpGonderici(IOptions<EpostaAyari> secenek) : IEpostaGonderici
{
    public async Task Gonder(string alici, string konu, string metin, string? dugme, string? baglanti)
    {
        var a = secenek.Value;
        var ileti = new MimeMessage { Subject = konu };
        ileti.From.Add(new MailboxAddress(a.GonderenAd, a.GonderenAdres));
        ileti.To.Add(MailboxAddress.Parse(alici));
        var html = WebUtility.HtmlEncode(metin).Replace("\n", "<br>");
        var dugmeHtml = baglanti is null ? "" : $"""<p style="margin:28px 0"><a href="{WebUtility.HtmlEncode(baglanti)}" style="background:#12335f;color:#fff;padding:14px 22px;text-decoration:none;font-weight:bold;display:inline-block">{WebUtility.HtmlEncode(dugme)}</a></p><p style="font-size:13px;color:#4b5563">Düğme çalışmazsa bu adresi tarayıcınıza yapıştırın:<br>{WebUtility.HtmlEncode(baglanti)}</p>""";
        ileti.Body = new BodyBuilder
        {
            TextBody = metin + (baglanti is null ? "" : $"\n\n{dugme}: {baglanti}"),
            HtmlBody = $"""<div lang="tr" style="font-family:Arial,sans-serif;font-size:16px;line-height:1.5;color:#1c2430;max-width:560px;margin:0 auto;padding:24px"><p style="font-weight:bold;color:#12335f">Öğretmen Gündemi</p><p>{html}</p>{dugmeHtml}</div>""",
        }.ToMessageBody();
        using var smtp = new SmtpClient { Timeout = 20_000 };
        await smtp.ConnectAsync(a.Sunucu, a.Port, a.Tls ? SecureSocketOptions.Auto : SecureSocketOptions.None);
        if (!string.IsNullOrEmpty(a.Kullanici)) await smtp.AuthenticateAsync(a.Kullanici, a.Sifre ?? "");
        await smtp.SendAsync(ileti);
        await smtp.DisconnectAsync(true);
    }
}
