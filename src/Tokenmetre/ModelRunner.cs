using System.Diagnostics;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace Tokenmetre;

public sealed class RunResult
{
    public string Text { get; init; } = "";
    public int InputTokens { get; init; }
    public int OutputTokens { get; init; }
    public int LatencyMs { get; init; }
    public string Source { get; init; } = "Simülasyon";
}

/// <summary>
/// Produces a model answer for the "Yeni çağrı" screen.
/// LOKAL models: tries LM Studio's OpenAI-compatible server, falls back to simulation.
/// API models: simulated — the system stores only the last four characters of a key.
/// Either way the caller stores the result with CALL cagri_kaydet(...).
/// </summary>
public static class ModelRunner
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(90) };

    public static int EstimateTokens(string text) => Math.Max(1, (int)Math.Round((text ?? "").Length / 3.2));

    public static async Task<RunResult> RunAsync(string model, string kind, string system, string user, double temperature)
    {
        if (kind == "LOKAL" && await LmStudioAliveAsync())
        {
            try { return await LmStudioAsync(model, system, user, temperature); }
            catch (Exception) { /* fall back to simulation */ }
        }
        return await SimulateAsync(model, kind, system, user);
    }

    private static async Task<bool> LmStudioAliveAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(800));
            using var resp = await Http.GetAsync(Session.LmStudioUrl.TrimEnd('/') + "/v1/models", cts.Token);
            return resp.IsSuccessStatusCode;
        }
        catch (Exception) { return false; }
    }

    private static async Task<RunResult> LmStudioAsync(string model, string system, string user, double temperature)
    {
        var body = JsonSerializer.Serialize(new
        {
            model,
            messages = new[] { new { role = "system", content = system }, new { role = "user", content = user } },
            temperature,
            max_tokens = 600,
        });
        var watch = Stopwatch.StartNew();
        using var resp = await Http.PostAsync(Session.LmStudioUrl.TrimEnd('/') + "/v1/chat/completions",
            new StringContent(body, Encoding.UTF8, "application/json"));
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadAsStringAsync();
        watch.Stop();

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var text = root.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "";
        int input = EstimateTokens(system + user), output = EstimateTokens(text);
        if (root.TryGetProperty("usage", out var usage))
        {
            if (usage.TryGetProperty("prompt_tokens", out var p)) input = p.GetInt32();
            if (usage.TryGetProperty("completion_tokens", out var c)) output = c.GetInt32();
        }
        return new RunResult
        {
            Text = text, InputTokens = input, OutputTokens = output,
            LatencyMs = Math.Max(1, (int)watch.ElapsedMilliseconds), Source = "LM Studio",
        };
    }

    private static readonly string[] Sentences =
    {
        "İsteğinizi şablondaki talimatlara göre ele aldım.",
        "Önce ana noktayı kısaca özetliyorum, ardından ayrıntıları veriyorum.",
        "Bu yanıt gerçek bir model çıktısının uzunluğunu ve yapısını taklit eder.",
        "Token sayıları ve gecikme süresi gerçekçi aralıklarda üretildi.",
        "Maliyet, kayıt sırasında veritabanındaki tetikleyici tarafından hesaplanır.",
        "Gerçek bir sağlayıcı bağlandığında bu metnin yerini modelin kendi yanıtı alır.",
    };

    private static async Task<RunResult> SimulateAsync(string model, string kind, string system, string user)
    {
        var rnd = new Random((model + user).GetHashCode());
        var picked = Sentences.OrderBy(_ => rnd.Next()).Take(rnd.Next(3, 7));
        var prompt = user.Trim();
        if (prompt.Length > 90) prompt = prompt[..90];
        var text = $"«{prompt}» için {model} yanıtı (simülasyon):\r\n\r\n" + string.Join(" ", picked);
        var output = rnd.Next(180, 650);
        var latency = kind == "API" ? rnd.Next(600, 2400) + output * 2 : rnd.Next(1500, 3500) + output * 9;
        await Task.Delay(Math.Min(1200, latency / 4));
        return new RunResult
        {
            Text = text, InputTokens = EstimateTokens(system) + EstimateTokens(user),
            OutputTokens = output, LatencyMs = latency, Source = "Simülasyon",
        };
    }
}
