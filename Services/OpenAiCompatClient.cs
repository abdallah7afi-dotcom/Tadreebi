using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;

namespace Tadreebi.Services;

/// <summary>
/// عميل بديل لأي خدمة متوافقة مع OpenAI (Groq، OpenRouter، Cloudflare، Together...).
/// يستقبل نفس رسائل Gemini ويحوّلها لنص. الصور لا تُقرأ هنا، وPDF يُستخرج نصه بـ PdfPig.
/// الإعداد: Fallback:BaseUrl و Fallback:ApiKey و Fallback:Model
/// </summary>
public class OpenAiCompatClient
{
    private readonly HttpClient _http;
    private readonly ILogger<OpenAiCompatClient> _log;
    private readonly string? _key;
    private readonly string _model;
    private readonly TimeSpan _timeout;
    private volatile string? _discovered;

    public OpenAiCompatClient(HttpClient http, IConfiguration config, ILogger<OpenAiCompatClient> log)
    {
        _http = http;
        _log = log;
        _key = config["Fallback:ApiKey"] ?? Environment.GetEnvironmentVariable("FALLBACK_API_KEY");
        _model = config["Fallback:Model"] ?? "llama-3.3-70b-versatile";
        _timeout = TimeSpan.FromSeconds(int.TryParse(config["Fallback:TimeoutSeconds"], out var t) ? t : 45);
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_key);

    public async Task<AiResult<string>> SendAsync(string system, List<object> geminiMessages, int maxTokens, bool json, CancellationToken ct)
    {
        var msgs = new List<object> { new { role = "system", content = system } };
        foreach (var m in ToNeutral(geminiMessages))
            msgs.Add(new { role = m.role, content = m.text });

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var model = _discovered ?? _model;
            var payload = new Dictionary<string, object>
            {
                ["model"] = model,
                ["messages"] = msgs,
                ["max_tokens"] = Math.Max(2048, maxTokens),
                ["temperature"] = 0.3
            };
            if (json) payload["response_format"] = new { type = "json_object" };

            using var req = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
            };
            req.Headers.Authorization = new("Bearer", _key);

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(_timeout);
            try
            {
                using var res = await _http.SendAsync(req, cts.Token);
                var body = await res.Content.ReadAsStringAsync(cts.Token);
                if (!res.IsSuccessStatusCode)
                {
                    _log.LogWarning("Fallback API error {Status} (model {Model}): {Body}", (int)res.StatusCode, model, body.Length > 400 ? body[..400] : body);

                    // الموديل غير موجود: نسأل الخدمة عن موديلاتها المتاحة ونعيد المحاولة مرة واحدة
                    if ((int)res.StatusCode is 404 or 400 && attempt == 0 && _discovered is null)
                    {
                        var found = await DiscoverModelAsync(ct);
                        if (found is not null && found != model)
                        {
                            _log.LogWarning("Fallback: switching model to {Model}", found);
                            _discovered = found;
                            continue;
                        }
                    }
                    return AiResult<string>.Fail("الخدمة البديلة للذكاء الاصطناعي غير متاحة حاليًا. حاول بعد قليل.");
                }
                using var doc = JsonDocument.Parse(body);
                var text = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()?.Trim();
                return string.IsNullOrEmpty(text)
                    ? AiResult<string>.Fail("رد الذكاء الاصطناعي كان فارغًا. جرّب مرة أخرى.")
                    : AiResult<string>.Success(text);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                return AiResult<string>.Fail("انتهت مهلة الاتصال بالذكاء الاصطناعي. حاول مرة أخرى.");
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException)
            {
                _log.LogWarning(ex, "Fallback provider failed");
                return AiResult<string>.Fail("تعذر الاتصال بخدمة الذكاء الاصطناعي. حاول مرة أخرى.");
            }
        }
        return AiResult<string>.Fail("الخدمة البديلة للذكاء الاصطناعي غير متاحة حاليًا. حاول بعد قليل.");
    }

    /// <summary>يجلب قائمة الموديلات من الخدمة ويختار موديل محادثة كبيرًا (يتجنب الصوت والحماية والتضمين).</summary>
    private async Task<string?> DiscoverModelAsync(CancellationToken ct)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "models");
            req.Headers.Authorization = new("Bearer", _key);
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(10));
            using var res = await _http.SendAsync(req, cts.Token);
            if (!res.IsSuccessStatusCode) return null;

            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(cts.Token));
            var ids = doc.RootElement.GetProperty("data").EnumerateArray()
                .Select(m => m.GetProperty("id").GetString())
                .Where(id => !string.IsNullOrEmpty(id)
                             && !Regex.IsMatch(id!, "whisper|guard|tts|orpheus|embed|playai|safeguard|moderation|vision-preview", RegexOptions.IgnoreCase))
                .Select(id => id!)
                .ToList();
            _log.LogInformation("Fallback models available: {Models}", string.Join(", ", ids));

            static int Score(string id) =>
                Regex.IsMatch(id, "70b|120b|versatile|large", RegexOptions.IgnoreCase) ? 0 :
                Regex.IsMatch(id, "instant|8b|flash|small", RegexOptions.IgnoreCase) ? 1 : 2;

            return ids.OrderBy(Score).FirstOrDefault();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Fallback model discovery failed");
            return null;
        }
    }

    /// <summary>يحوّل رسائل Gemini {role, parts[]} إلى (role, text).</summary>
    private static List<(string role, string text)> ToNeutral(List<object> geminiMessages)
    {
        var list = new List<(string, string)>();
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(geminiMessages));
        foreach (var m in doc.RootElement.EnumerateArray())
        {
            var role = m.GetProperty("role").GetString() == "model" ? "assistant" : "user";
            var sb = new StringBuilder();
            foreach (var part in m.GetProperty("parts").EnumerateArray())
            {
                if (part.TryGetProperty("text", out var t)) sb.AppendLine(t.GetString());
                else if (part.TryGetProperty("inlineData", out var d))
                {
                    var mime = d.GetProperty("mimeType").GetString();
                    if (mime == "application/pdf")
                        sb.AppendLine("<file type=\"pdf\">").AppendLine(PdfText(d.GetProperty("data").GetString()!)).AppendLine("</file>");
                    else
                        sb.AppendLine("[صورة مرفقة: لا يمكن قراءتها في هذا الوضع]");
                }
            }
            list.Add((role, sb.ToString().Trim()));
        }
        return list;
    }

    private static string PdfText(string base64)
    {
        try
        {
            using var pdf = PdfDocument.Open(Convert.FromBase64String(base64));
            var sb = new StringBuilder();
            foreach (var page in pdf.GetPages())
            {
                sb.AppendLine(page.Text);
                if (sb.Length > 40_000) break;
            }
            var text = sb.ToString().Trim();
            if (text.Length == 0) return "[PDF بدون نص قابل للقراءة (ربما ممسوح ضوئيًا)]";
            return text.Length > 40_000 ? text[..40_000] + "\n[... تم اقتطاع الباقي]" : text;
        }
        catch
        {
            return "[تعذرت قراءة ملف PDF]";
        }
    }
}
