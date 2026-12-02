using System.Text.Encodings.Web;
using System.Text.Json;
using Tadreebi.Models;

namespace Tadreebi.Services;

/// <summary>
/// تخزين المستخدمين وبياناتهم في ملف JSON (App_Data/data.json). مناسب للنسخة الأولية.
/// الخطوة التالية: قاعدة بيانات (EF Core) مع الإبقاء على نفس الواجهة.
/// </summary>
public class UserStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly object _lock = new();
    private readonly string _path;
    private readonly List<User> _users;

    /// <summary>مجلد البيانات والملفات المرفوعة. يمكن تغييره بالإعداد Storage:DataPath (مثلًا /home/data على Azure).</summary>
    public string DataDir { get; }

    public UserStore(IWebHostEnvironment env, IConfiguration config, ILogger<UserStore> log)
    {
        var custom = config["Storage:DataPath"];
        var dir = string.IsNullOrWhiteSpace(custom) ? Path.Combine(env.ContentRootPath, "App_Data") : custom;
        DataDir = dir;
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "data.json");
        _users = Load(log);
    }

    public User? FindById(Guid id)
    {
        lock (_lock) return _users.FirstOrDefault(u => u.Id == id);
    }

    public User? FindByEmail(string email)
    {
        lock (_lock) return _users.FirstOrDefault(u => u.Email.Equals(email, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>يضيف مستخدمًا جديدًا. يرجع false إذا كان البريد مسجلًا من قبل.</summary>
    public bool TryAdd(User user)
    {
        lock (_lock)
        {
            if (_users.Any(u => u.Email.Equals(user.Email, StringComparison.OrdinalIgnoreCase))) return false;
            _users.Add(user);
            SaveLocked();
            return true;
        }
    }

    /// <summary>يعدّل بيانات مستخدم ويحفظها بشكل آمن للتزامن.</summary>
    public void Update(User user, Action<User> change)
    {
        lock (_lock)
        {
            change(user);
            SaveLocked();
        }
    }

    private List<User> Load(ILogger log)
    {
        if (!File.Exists(_path)) return new List<User>();
        try
        {
            var json = File.ReadAllText(_path);
            return JsonSerializer.Deserialize<List<User>>(json, JsonOptions) ?? new List<User>();
        }
        catch (Exception ex)
        {
            var backup = Path.Combine(Path.GetDirectoryName(_path)!, $"data.corrupt-{DateTime.UtcNow:yyyyMMddHHmmss}.json");
            File.Copy(_path, backup, overwrite: true);
            log.LogError(ex, "ملف البيانات تالف. تم نسخه إلى {Backup} والبدء بقاعدة فارغة.", backup);
            return new List<User>();
        }
    }

    private void SaveLocked()
    {
        var tmp = _path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(_users, JsonOptions));
        File.Move(tmp, _path, overwrite: true);
    }
}
