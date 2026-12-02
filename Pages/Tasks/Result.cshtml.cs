using Microsoft.AspNetCore.Mvc;
using Tadreebi.Models;
using Tadreebi.Services;

namespace Tadreebi.Pages.Tasks;

public class TaskResultModel : AppPageModel
{
    public TaskResultModel(UserStore store) : base(store) { }

    public TaskItem Item { get; private set; } = null!;
    public TaskResult Result => Item.Result!;
    public TaskItem? NextTask => Me.Tasks.FirstOrDefault(t => t.State == TaskState.Suggested);
    public List<int> History => Me.CompletedTasks.Select(t => t.Result!.Overall).ToList();

    public IActionResult OnGet(int id)
    {
        var t = Me.Tasks.FirstOrDefault(x => x.Id == id);
        if (t is null) return NotFound();
        if (t.State != TaskState.Completed || t.Result is null)
            return RedirectToPage("Details", new { id });

        Item = t;
        return Page();
    }
}
