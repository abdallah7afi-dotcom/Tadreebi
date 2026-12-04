using Microsoft.AspNetCore.Mvc;
using Tadreebi.Models;
using Tadreebi.Services;

namespace Tadreebi.Pages;

public class CoachModel : AppPageModel
{
    private const long MaxFileBytes = 10 * 1024 * 1024;
    private const int MaxFilesPerMessage = 3;
    private const int MaxStoredMessages = 100;

    private readonly IAiService _ai;
    private readonly AiUsageLimiter _limiter;

    public CoachModel(UserStore store, IAiService ai, AiUsageLimiter limiter) : base(store)
    {
        _ai = ai;
        _limiter = limiter;
    }

    [BindProperty] public string? Text { get; set; }
    [TempData] public string? Message { get; set; }

    public IReadOnlyList<ChatMessage> Messages => Me.Chat;
    public bool AiReady => _ai.IsConfigured;

    public void OnGet() { }

    public async Task<IActionResult> OnPostSendAsync(List<IFormFile> files)
    {
        var text = Text?.Trim() ?? "";
        files = files.Where(f => f.Length > 0).ToList();

        if (text.Length == 0 && files.Count == 0)
            ModelState.AddModelError("", "اكتب سؤالك أو أرفق ملفًا.");
        if (text.Length > 4000)
            ModelState.AddModelError("", "الرسالة طويلة (الحد 4000 حرف).");
        if (files.Count > MaxFilesPerMessage)
            ModelState.AddModelError("", $"الحد الأقصى {MaxFilesPerMessage} ملفات في الرسالة الواحدة.");
        if (!ModelState.IsValid) return Page();

        var attachments = new List<Attachment>();
        foreach (var f in files)
        {
            if (f.Length > MaxFileBytes)
            {
                ModelState.AddModelError("", $"الملف «{Path.GetFileName(f.FileName)}» أكبر من 10 MB.");
                continue;
            }
            using var ms = new MemoryStream();
            await f.CopyToAsync(ms);
            try
            {
                attachments.Add(FileTextExtractor.Read(Path.GetFileName(f.FileName), ms.ToArray()));
            }
            catch (InvalidDataException ex)
            {
                ModelState.AddModelError("", ex.Message);
            }
        }
        if (!ModelState.IsValid) return Page();

        if (!_limiter.TryAcquire(Me.Id, out var reason))
        {
            ModelState.AddModelError("", reason!);
            return Page();
        }

        var result = await _ai.ChatAsync(Me, text, attachments, HttpContext.RequestAborted);
        if (!result.Ok)
        {
            ModelState.AddModelError("", result.Error!);
            return Page();
        }

        Store.Update(Me, u =>
        {
            u.Chat.Add(new ChatMessage { Role = "user", Text = text, Attachments = attachments.Select(a => a.Name).ToList() });
            u.Chat.Add(new ChatMessage { Role = "assistant", Text = result.Value! });
            if (u.Chat.Count > MaxStoredMessages) u.Chat.RemoveRange(0, u.Chat.Count - MaxStoredMessages);
        });

        Text = null;
        return RedirectToPage();
    }

    public IActionResult OnPostClear()
    {
        Store.Update(Me, u => u.Chat.Clear());
        Message = "تم مسح المحادثة.";
        return RedirectToPage();
    }
}
