using Microsoft.AspNetCore.Mvc;
using Tadreebi.Models;
using Tadreebi.Services;

namespace Tadreebi.Pages.Tasks;

public class TasksIndexModel : AppPageModel
{
    private readonly IAiService _ai;
    private readonly AiUsageLimiter _limiter;

    public TasksIndexModel(UserStore store, IAiService ai, AiUsageLimiter limiter) : base(store)
    {
        _ai = ai;
        _limiter = limiter;
    }

    [TempData] public string? Message { get; set; }
    [TempData] public string? Error { get; set; }

    public IEnumerable<TaskItem> Items => Me.Tasks.Where(t => t.State != TaskState.Ignored);
    public bool AiReady => _ai.IsConfigured;

    public void OnGet() { }

    public async Task<IActionResult> OnPostSuggestAsync()
    {
        if (!_limiter.TryAcquire(Me.Id, out var reason))
        {
            Error = reason;
            return RedirectToPage();
        }

        var result = await _ai.SuggestTasksAsync(Me, HttpContext.RequestAborted);
        if (!result.Ok)
        {
            Error = result.Error;
            return RedirectToPage();
        }

        Store.Update(Me, u =>
        {
            // المهام المقترحة التي لم تبدأ تُستبدل بالجديدة. المهام الجارية والمكتملة تبقى.
            u.Tasks.RemoveAll(t => t.State == TaskState.Suggested);
            var first = true;
            foreach (var t in result.Value!.Tasks)
            {
                t.Id = u.NextTaskId++;
                t.State = TaskState.Suggested;
                t.Recommended = first;
                first = false;
                u.Tasks.Add(t);
            }
            u.LastAnalysis = result.Value.Analysis;
        });

        Message = "اقترح الذكاء الاصطناعي مهامًا جديدة بناءً على مهاراتك وتقييماتك.";
        return RedirectToPage();
    }

    public IActionResult OnPostStart(int id)
    {
        var t = Me.Tasks.FirstOrDefault(x => x.Id == id);
        if (t is not { State: TaskState.Suggested }) return RedirectToPage();
        Store.Update(Me, _ => t.State = TaskState.InProgress);
        return RedirectToPage("Details", new { id });
    }

    public IActionResult OnPostIgnore(int id)
    {
        var t = Me.Tasks.FirstOrDefault(x => x.Id == id);
        if (t is { State: TaskState.Suggested }) Store.Update(Me, _ => t.State = TaskState.Ignored);
        return RedirectToPage();
    }
}
