using Microsoft.AspNetCore.Mvc;
using Tadreebi.Models;
using Tadreebi.Services;

namespace Tadreebi.Pages.Tasks;

public class TaskDetailsModel : AppPageModel
{
    private const long MaxFileBytes = 10 * 1024 * 1024;
    private const int MaxFiles = 8;

    private readonly IWebHostEnvironment _env;
    private readonly IAiService _ai;
    private readonly AiUsageLimiter _limiter;

    public TaskDetailsModel(UserStore store, IWebHostEnvironment env, IAiService ai, AiUsageLimiter limiter) : base(store)
    {
        _env = env;
        _ai = ai;
        _limiter = limiter;
    }

    public TaskItem Item { get; private set; } = null!;
    public IEnumerable<TaskItem> SideTasks => Me.Tasks.Where(t => t.State != TaskState.Ignored);
    public bool AiReady => _ai.IsConfigured;

    [TempData] public string? Message { get; set; }

    public IActionResult OnGet(int? id) => Load(id) ?? Page();

    public IActionResult OnPostStart(int? id)
    {
        if (Load(id) is { } bad) return bad;
        if (Item.State == TaskState.Suggested) Store.Update(Me, _ => Item.State = TaskState.InProgress);
        return RedirectToPage(new { id = Item.Id });
    }

    public IActionResult OnPostDeleteFile(int? id, string name)
    {
        if (Load(id) is { } bad) return bad;
        if (Item.State != TaskState.InProgress) return RedirectToPage(new { id = Item.Id });

        var safe = SafeName(name);
        var path = Path.Combine(UploadFolder(), safe);
        if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
        Store.Update(Me, _ => Item.Files.RemoveAll(f => f.Name == safe));
        return RedirectToPage(new { id = Item.Id });
    }

    public Task<IActionResult> OnPostDraftAsync(int? id, List<IFormFile> files) => SaveAsync(id, files, submit: false);

    public Task<IActionResult> OnPostSubmitAsync(int? id, List<IFormFile> files) => SaveAsync(id, files, submit: true);

    private async Task<IActionResult> SaveAsync(int? id, List<IFormFile> files, bool submit)
    {
        if (Load(id) is { } bad) return bad;
        if (Item.State != TaskState.InProgress) return RedirectToPage(new { id = Item.Id });

        await SaveUploadsAsync(files);

        if (submit && Item.Files.Count == 0)
            ModelState.AddModelError("", "ارفع ملفًا واحدًا على الأقل قبل تسليم المهمة.");
        if (!ModelState.IsValid) return Page();

        if (!submit)
        {
            Message = "تم حفظ المسودة.";
            return RedirectToPage(new { id = Item.Id });
        }

        // قراءة الملفات المحفوظة للتقييم
        var attachments = new List<Attachment>();
        foreach (var f in Item.Files)
        {
            try
            {
                var bytes = await System.IO.File.ReadAllBytesAsync(Path.Combine(UploadFolder(), f.Name));
                attachments.Add(FileTextExtractor.Read(f.Name, bytes));
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException)
            {
                ModelState.AddModelError("", ex is InvalidDataException ? ex.Message : $"تعذر قراءة الملف «{f.Name}». احذفه وأعد رفعه.");
            }
        }
        if (!ModelState.IsValid) return Page();

        if (!_limiter.TryAcquire(Me.Id, out var reason))
        {
            ModelState.AddModelError("", reason!);
            return Page();
        }

        var result = await _ai.EvaluateTaskAsync(Me, Item, attachments, HttpContext.RequestAborted);
        if (!result.Ok)
        {
            ModelState.AddModelError("", $"{result.Error} ملفاتك محفوظة، تقدر تعيد التسليم لاحقًا.");
            return Page();
        }

        var eval = result.Value!;
        Store.Update(Me, u =>
        {
            Item.Result = new TaskResult
            {
                Overall = (int)Math.Round(eval.Criteria.Average(c => c.Percent)),
                Criteria = eval.Criteria,
                AiNotes = eval.Notes
            };
            Item.State = TaskState.Completed;
            Item.SubmittedOn = DateOnly.FromDateTime(DateTime.Today);

            foreach (var (skill, score) in eval.SkillScores)
            {
                if (u.SkillScores.TryGetValue(skill, out var old)) u.SkillScores[skill] = (old + score) / 2;
                else if (u.SkillScores.Count < 30) u.SkillScores[skill] = score;
            }
        });

        return RedirectToPage("Result", new { id = Item.Id });
    }

    private async Task SaveUploadsAsync(List<IFormFile> files)
    {
        var folder = UploadFolder();
        Directory.CreateDirectory(folder);

        foreach (var file in files.Where(f => f.Length > 0))
        {
            var name = SafeName(file.FileName);

            if (file.Length > MaxFileBytes)
            {
                ModelState.AddModelError("", $"الملف «{name}» أكبر من 10 MB.");
                continue;
            }
            if (Item.Files.Count >= MaxFiles && Item.Files.All(f => f.Name != name))
            {
                ModelState.AddModelError("", $"الحد الأقصى {MaxFiles} ملفات للمهمة.");
                break;
            }

            using var ms = new MemoryStream();
            await file.CopyToAsync(ms);
            var bytes = ms.ToArray();

            try
            {
                FileTextExtractor.Read(name, bytes); // تحقق من الصيغة والمحتوى
            }
            catch (InvalidDataException ex)
            {
                ModelState.AddModelError("", ex.Message);
                continue;
            }

            await System.IO.File.WriteAllBytesAsync(Path.Combine(folder, name), bytes);
            Store.Update(Me, _ =>
            {
                Item.Files.RemoveAll(f => f.Name == name);
                Item.Files.Add(new UploadedFile(name, bytes.Length));
            });
        }
    }

    private string UploadFolder() =>
        Path.Combine(Store.DataDir, "uploads", Me.Id.ToString("N"), Item.Id.ToString());

    private static string SafeName(string raw)
    {
        var n = Path.GetFileName(raw ?? "");
        foreach (var c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
        if (n.Length > 100)
        {
            var ext = Path.GetExtension(n);
            n = n[..(100 - ext.Length)] + ext;
        }
        return string.IsNullOrWhiteSpace(n) ? "file" : n;
    }

    private IActionResult? Load(int? id)
    {
        if (id is null) return RedirectToPage("Index");
        var t = Me.Tasks.FirstOrDefault(x => x.Id == id.Value);
        if (t is null) return NotFound();
        Item = t;
        return null;
    }
}
