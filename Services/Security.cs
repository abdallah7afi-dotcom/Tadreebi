using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Tadreebi.Services;

/// <summary>تشفير كلمات السر بـ PBKDF2-SHA256 مع salt عشوائي.</summary>
public static class PasswordService
{
    private const int Iterations = 210_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;

    private static readonly string DummyHash = Hash("dummy-password-for-timing-only");

    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
        return $"v1.{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string password, string stored)
    {
        try
        {
            var parts = stored.Split('.');
            if (parts.Length != 4 || parts[0] != "v1") return false;
            var iterations = int.Parse(parts[1]);
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>يستهلك نفس وقت التحقق حتى لا يُعرف إن كان البريد مسجلًا.</summary>
    public static void BurnTime(string password) => Verify(password, DummyHash);
}

/// <summary>يمنع تخمين كلمة السر: 5 محاولات فاشلة تقفل المحاولة 5 دقائق.</summary>
public class LoginThrottle
{
    private const int MaxFails = 5;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan LockFor = TimeSpan.FromMinutes(5);

    private record Entry(int Fails, DateTime First, DateTime? LockedUntil);

    private readonly ConcurrentDictionary<string, Entry> _entries = new();

    public bool IsLocked(string key, out TimeSpan remaining)
    {
        remaining = TimeSpan.Zero;
        if (_entries.TryGetValue(key, out var e) && e.LockedUntil is { } until && until > DateTime.UtcNow)
        {
            remaining = until - DateTime.UtcNow;
            return true;
        }
        return false;
    }

    public void Fail(string key)
    {
        var now = DateTime.UtcNow;
        _entries.AddOrUpdate(key,
            _ => new Entry(1, now, null),
            (_, old) =>
            {
                var fresh = now - old.First > Window;
                var fails = fresh ? 1 : old.Fails + 1;
                var first = fresh ? now : old.First;
                return new Entry(fails, first, fails >= MaxFails ? now + LockFor : null);
            });
    }

    public void Success(string key) => _entries.TryRemove(key, out _);
}

/// <summary>يحمي تكلفة الذكاء الاصطناعي: فاصل بين الطلبات وحد يومي لكل مستخدم.</summary>
public class AiUsageLimiter
{
    private const int MaxPerDay = 60;
    private static readonly TimeSpan MinGap = TimeSpan.FromSeconds(8);

    private readonly ConcurrentDictionary<Guid, Queue<DateTime>> _calls = new();

    public bool TryAcquire(Guid userId, out string? reason)
    {
        var q = _calls.GetOrAdd(userId, _ => new Queue<DateTime>());
        lock (q)
        {
            var now = DateTime.UtcNow;
            while (q.Count > 0 && now - q.Peek() > TimeSpan.FromHours(24)) q.Dequeue();

            if (q.Count >= MaxPerDay)
            {
                reason = "وصلت للحد اليومي لطلبات الذكاء الاصطناعي. جرّب غدًا.";
                return false;
            }
            if (q.Count > 0 && now - q.Last() < MinGap)
            {
                reason = "انتظر بضع ثوانٍ قبل الطلب التالي.";
                return false;
            }
            q.Enqueue(now);
            reason = null;
            return true;
        }
    }
}
