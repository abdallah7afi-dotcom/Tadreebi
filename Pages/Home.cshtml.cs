using Microsoft.AspNetCore.Mvc;
using Tadreebi.Models;
using Tadreebi.Services;

namespace Tadreebi.Pages;

public class HomeModel : AppPageModel
{
    public HomeModel(UserStore store) : base(store) { }

    public TaskItem? NextTask => Me.NextTask;
    public int Completed => Me.Tasks.Count(t => t.State == TaskState.Completed);
    public int InProgress => Me.Tasks.Count(t => t.State == TaskState.InProgress);
    public int Suggested => Me.Tasks.Count(t => t.State == TaskState.Suggested);
    public int WeeksEvaluated => Me.SubmittedWeeks.Count();
    public DateOnly? LastWeekly => Me.SubmittedWeeks.LastOrDefault()?.SubmittedOn;

    public void OnGet() { }

    public IActionResult OnPostStart(int id)
    {
        var t = Me.Tasks.FirstOrDefault(x => x.Id == id);
        if (t is { State: TaskState.Suggested }) Store.Update(Me, _ => t.State = TaskState.InProgress);
        return RedirectToPage("/Tasks/Details", new { id });
    }
}
