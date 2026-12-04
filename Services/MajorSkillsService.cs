using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Tadreebi.Services;

public record MajorSkillsResult(List<string> Skills, string Source, string? Field);

/// <summary>
/// يقترح المهارات الجامعية من التخصص: أولًا من قاعدة التخصصات الجاهزة (فوري)،
/// وإن كان التخصص غير معروف يحلّله الذكاء الاصطناعي (مع تخزين مؤقت وحد للاستخدام لكل IP).
/// </summary>
public class MajorSkillsService
{
    private const int AiCallsPerHourPerIp = 15;

    private readonly ConcurrentDictionary<string, (DateTime At, List<string> Skills)> _cache = new();
    private readonly ConcurrentDictionary<string, Queue<DateTime>> _calls = new();

    public static string? Clean(string? major)
    {
        if (string.IsNullOrWhiteSpace(major)) return null;
        major = Regex.Replace(major, @"[^\p{L}\p{N}\s\-&()/.+#]", "");
        major = Regex.Replace(major, @"\s+", " ").Trim();
        return major.Length is >= 2 and <= 80 ? major : null;
    }

    public async Task<MajorSkillsResult> GetAsync(IAiService ai, string? rawMajor, string ip, CancellationToken ct)
    {
        var major = Clean(rawMajor);
        if (major is null) return new(new(), "none", null);

        var hit = MajorCatalog.Match(major);
        if (hit is not null) return new(hit.Skills.ToList(), "catalog", hit.Name);

        var key = MajorCatalog.Normalize(major);
        if (_cache.TryGetValue(key, out var cached) && DateTime.UtcNow - cached.At < TimeSpan.FromDays(7))
            return new(cached.Skills.ToList(), "ai", null);

        if (ai.IsConfigured && AllowAi(ip))
        {
            var r = await ai.SuggestMajorSkillsAsync(major, ct);
            if (r.Ok && r.Value is { Count: > 0 })
            {
                if (_cache.Count > 2000) _cache.Clear();
                _cache[key] = (DateTime.UtcNow, r.Value);
                return new(r.Value, "ai", null);
            }
        }
        return new(new(), "none", null);
    }

    private bool AllowAi(string ip)
    {
        var q = _calls.GetOrAdd(ip, _ => new Queue<DateTime>());
        lock (q)
        {
            var cutoff = DateTime.UtcNow.AddHours(-1);
            while (q.Count > 0 && q.Peek() < cutoff) q.Dequeue();
            if (q.Count >= AiCallsPerHourPerIp) return false;
            q.Enqueue(DateTime.UtcNow);
            return true;
        }
    }
}
