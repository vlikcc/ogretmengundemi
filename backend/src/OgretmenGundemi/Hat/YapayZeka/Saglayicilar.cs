using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Anthropic;
using Anthropic.Models.Beta.Messages;

namespace OgretmenGundemi.Hat.YapayZeka;

public record YzIstek(string Sistem, string Mesaj, JsonObject Sema, int AzamiCikti);
public record YzYanit(string Metin, int GirdiToken, int CiktiToken);

/// <summary>Sağlayıcıdan bağımsız arayüz: şemaya uyan bir JSON metni ister. Model değişse de hattın kodu değişmez.</summary>
public interface IYapayZekaSaglayici
{
    Task<YzYanit> Uret(string model, YzIstek istek, CancellationToken iptal);
}

/// <summary>Geçici olmayan yapay zeka hatası (reddetme, kesilmiş yanıt, bozuk JSON).</summary>
public class YapayZekaHatasi(string mesaj) : Exception(mesaj);

public class SaglayiciAyari
{
    public string? Anahtar { get; set; }
    public string? Adres { get; set; }
    public string Model { get; set; } = "";
    /// <summary>1 milyon token başına USD.</summary>
    public decimal GirdiFiyati { get; set; }
    public decimal CiktiFiyati { get; set; }
}

public class AdimAyari
{
    public string? Saglayici { get; set; }
    public string? Model { get; set; }
    /// <summary>Adımın modeli sağlayıcının varsayılanından farklıysa kendi fiyatı.</summary>
    public decimal? GirdiFiyati { get; set; }
    public decimal? CiktiFiyati { get; set; }
}

public class YapayZekaAyari
{
    public string Saglayici { get; set; } = "";
    public Dictionary<string, AdimAyari> Adimlar { get; set; } = [];
    public SaglayiciAyari Gemini { get; set; } = new();
    public SaglayiciAyari Claude { get; set; } = new();
    public SaglayiciAyari Yerel { get; set; } = new();

    public bool Deneme => Saglayici.Equals("Deneme", StringComparison.OrdinalIgnoreCase);

    public SaglayiciAyari Bul(string ad) => ad.ToLowerInvariant() switch
    {
        "gemini" => Gemini,
        "claude" => Claude,
        "yerel" => Yerel,
        _ => throw new InvalidOperationException($"Bilinmeyen yapay zeka sağlayıcısı: {ad}"),
    };

    /// <summary>Hat çalışabilir mi? Değilse yönetim panelinde gösterilecek neden.</summary>
    public string? Eksik()
    {
        if (Deneme) return null;
        if (Saglayici == "") return "Yapay zeka sağlayıcısı seçilmemiş. Kaynaklar taranır, içerik kuyrukta bekler.";
        foreach (var ad in Adimlar.Values.Select(a => a.Saglayici).Append(Saglayici).Where(a => !string.IsNullOrEmpty(a)).Distinct())
        {
            var s = Bul(ad!);
            if (ad!.Equals("yerel", StringComparison.OrdinalIgnoreCase) ? string.IsNullOrEmpty(s.Adres) : string.IsNullOrEmpty(s.Anahtar))
                return $"{ad} için erişim bilgisi girilmemiş. Kaynaklar taranır, içerik kuyrukta bekler.";
        }
        return null;
    }
}

public class GeminiSaglayici(HttpClient http, SaglayiciAyari ayar) : IYapayZekaSaglayici
{
    public async Task<YzYanit> Uret(string model, YzIstek istek, CancellationToken iptal)
    {
        using var mesaj = new HttpRequestMessage(HttpMethod.Post, $"{(ayar.Adres ?? "https://generativelanguage.googleapis.com").TrimEnd('/')}/v1beta/models/{model}:generateContent")
        {
            Content = JsonContent.Create(new JsonObject
            {
                ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = istek.Sistem }) },
                ["contents"] = new JsonArray(new JsonObject { ["role"] = "user", ["parts"] = new JsonArray(new JsonObject { ["text"] = istek.Mesaj }) }),
                ["generationConfig"] = new JsonObject
                {
                    ["responseMimeType"] = "application/json",
                    ["responseJsonSchema"] = istek.Sema.DeepClone(),
                    ["maxOutputTokens"] = istek.AzamiCikti,
                },
            }),
        };
        mesaj.Headers.Add("x-goog-api-key", ayar.Anahtar);
        using var yanit = await http.SendAsync(mesaj, iptal);
        var govde = await yanit.Content.ReadAsStringAsync(iptal);
        if (!yanit.IsSuccessStatusCode) throw new HttpRequestException($"Gemini {(int)yanit.StatusCode}: {Ortak.Metin.Kes(govde, 300)}", null, yanit.StatusCode);
        using var j = JsonDocument.Parse(govde);
        var aday = j.RootElement.TryGetProperty("candidates", out var a) && a.GetArrayLength() > 0 ? a[0] : throw new YapayZekaHatasi("Gemini yanıt vermeyi reddetti.");
        var neden = aday.TryGetProperty("finishReason", out var f) ? f.GetString() : null;
        if (neden is not (null or "STOP")) throw new YapayZekaHatasi($"Gemini yanıtı tamamlamadı: {neden}");
        var metin = string.Concat(aday.GetProperty("content").GetProperty("parts").EnumerateArray()
            .Where(p => !(p.TryGetProperty("thought", out var t) && t.GetBoolean()))
            .Select(p => p.TryGetProperty("text", out var t) ? t.GetString() : ""));
        var k = j.RootElement.GetProperty("usageMetadata");
        int Say(string ad) => k.TryGetProperty(ad, out var v) ? v.GetInt32() : 0;
        return new(metin, Say("promptTokenCount"), Say("candidatesTokenCount") + Say("thoughtsTokenCount"));
    }
}

public class ClaudeSaglayici(SaglayiciAyari ayar) : IYapayZekaSaglayici
{
    private readonly AnthropicClient _istemci = string.IsNullOrEmpty(ayar.Adres)
        ? new() { ApiKey = ayar.Anahtar }
        : new() { ApiKey = ayar.Anahtar, BaseUrl = ayar.Adres };

    public async Task<YzYanit> Uret(string model, YzIstek istek, CancellationToken iptal)
    {
        var yanit = await _istemci.Beta.Messages.Create(new MessageCreateParams
        {
            Model = model,
            MaxTokens = istek.AzamiCikti,
            System = istek.Sistem,
            Messages = [new BetaUserMessageParam { Content = istek.Mesaj }],
            OutputConfig = new BetaOutputConfig
            {
                Effort = Effort.Low,
                Format = new BetaJsonOutputFormat { Schema = istek.Sema.ToDictionary(x => x.Key, x => JsonSerializer.SerializeToElement(x.Value)) },
            },
            // Güvenlik sınıflandırıcısı bir haberi yanlışlıkla reddederse aynı çağrıda önerilen modele geçer.
            Betas = ["server-side-fallback-2026-07-01"],
            Fallbacks = new Default(),
        }, iptal);
        if (yanit.StopReason != "end_turn") throw new YapayZekaHatasi($"Claude yanıtı tamamlamadı: {yanit.StopReason}");
        var metin = yanit.Content.Select(b => b.Value).OfType<BetaTextBlock>().LastOrDefault()?.Text ?? "";
        return new(metin, (int)yanit.Usage.InputTokens, (int)yanit.Usage.OutputTokens);
    }
}

/// <summary>Kendi sunucuda çalışan açık kaynak model: Ollama, vLLM ya da llama.cpp'nin ortak sohbet arayüzü.</summary>
public class YerelSaglayici(HttpClient http, SaglayiciAyari ayar) : IYapayZekaSaglayici
{
    public async Task<YzYanit> Uret(string model, YzIstek istek, CancellationToken iptal)
    {
        using var mesaj = new HttpRequestMessage(HttpMethod.Post, $"{ayar.Adres!.TrimEnd('/')}/v1/chat/completions")
        {
            Content = JsonContent.Create(new JsonObject
            {
                ["model"] = model,
                ["max_tokens"] = istek.AzamiCikti,
                ["messages"] = new JsonArray(
                    new JsonObject { ["role"] = "system", ["content"] = istek.Sistem },
                    new JsonObject { ["role"] = "user", ["content"] = istek.Mesaj }),
                ["response_format"] = new JsonObject
                {
                    ["type"] = "json_schema",
                    ["json_schema"] = new JsonObject { ["name"] = "yanit", ["strict"] = true, ["schema"] = istek.Sema.DeepClone() },
                },
            }),
        };
        if (!string.IsNullOrEmpty(ayar.Anahtar)) mesaj.Headers.Authorization = new("Bearer", ayar.Anahtar);
        using var yanit = await http.SendAsync(mesaj, iptal);
        var govde = await yanit.Content.ReadAsStringAsync(iptal);
        if (!yanit.IsSuccessStatusCode) throw new HttpRequestException($"Yerel model {(int)yanit.StatusCode}: {Ortak.Metin.Kes(govde, 300)}", null, yanit.StatusCode);
        using var j = JsonDocument.Parse(govde);
        var secim = j.RootElement.GetProperty("choices")[0];
        if (secim.TryGetProperty("finish_reason", out var f) && f.GetString() == "length") throw new YapayZekaHatasi("Yerel model yanıtı tamamlamadı.");
        var k = j.RootElement.TryGetProperty("usage", out var u) ? u : default;
        int Say(string ad) => k.ValueKind == JsonValueKind.Object && k.TryGetProperty(ad, out var v) ? v.GetInt32() : 0;
        return new(secim.GetProperty("message").GetProperty("content").GetString() ?? "", Say("prompt_tokens"), Say("completion_tokens"));
    }
}
