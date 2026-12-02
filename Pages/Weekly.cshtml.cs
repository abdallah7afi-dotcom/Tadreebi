using Microsoft.AspNetCore.Mvc;
using Tadreebi.Models;
using Tadreebi.Services;

namespace Tadreebi.Pages;

public class WeeklyInput
{
    public string? Accomplished { get; set; }
    public string[]? Skills { get; set; }
    public string? ExtraSkill { get; set; }
    public string? Difficulties { get; set; }
    public int Rating { get; set; }
}

public class WeeklyModel : AppPageModel
{
    public WeeklyModel(UserStore store) : base(store) { }

    [BindProperty] public WeeklyInput Input { get; set; } = new();
    [TempData] public string? Message { get; set; }

    public int WeekNumber => Me.CurrentWeekNumber;
    public IEnumerable<WeeklyEvaluation> Previous => Me.SubmittedWeeks.OrderByDescending(w => w.Week);

    public List<string> SkillOptions =>
        Me.UniversitySkills
            .Concat(Me.SkillScores.Keys)
            .Concat(Me.Weeks.SelectMany(w => w.Skills))
            .Concat(Input.Skills ?? Array.Empty<string>())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public void OnGet()
    {
        var d = Me.Draft;
        Input = new WeeklyInput
        {
            Accomplished = d?.Accomplished,
            Skills = d?.Skills.ToArray(),
            Difficulties = d?.Difficulties,
            Rating = d?.Rating ?? 0
        };
    }

    public IActionResult OnPostDraft()
    {
        if (!ValidateLengths()) return Page();
        Save(submit: false);
        Message = "تم حفظ المسودة.";
        return RedirectToPage();
    }

    public IActionResult OnPostSubmit()
    {
        if (string.IsNullOrWhiteSpace(Input.Accomplished))
            ModelState.AddModelError("", "اكتب ما أنجزته هذا الأسبوع قبل الإرسال.");
        if (Input.Rating is < 1 or > 5)
            ModelState.AddModelError("", "اختر تقييمك لهذا الأسبوع من 1 إلى 5.");
        ValidateLengths();

        if (!ModelState.IsValid) return Page();

        var week = WeekNumber;
        Save(submit: true);
        Message = $"تم إرسال تقييم الأسبوع {week}. الآن اطلب مهامًا جديدة تناسب أداءك من صفحة المهام المقترحة.";
        return RedirectToPage();
    }

    private bool ValidateLengths()
    {
        if ((Input.Accomplished?.Length ?? 0) > 2000)
            ModelState.AddModelError("", "وصف الإنجاز طويل (الحد 2000 حرف).");
        if ((Input.Difficulties?.Length ?? 0) > 1000)
            ModelState.AddModelError("", "وصف الصعوبات طويل (الحد 1000 حرف).");
        return ModelState.IsValid;
    }

    private void Save(bool submit)
    {
        var skills = (Input.Skills ?? Array.Empty<string>()).ToList();
        if (!string.IsNullOrWhiteSpace(Input.ExtraSkill))
        {
            skills.AddRange(Input.ExtraSkill.Split(new[] { ',', '،' },
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }
        skills = skills.Where(s => s.Length is > 0 and <= 50).Distinct(StringComparer.OrdinalIgnoreCase).Take(20).ToList();

        Store.Update(Me, u =>
        {
            var w = u.Draft;
            if (w is null)
            {
                w = new WeeklyEvaluation();
                u.Weeks.Add(w);
            }

            w.Accomplished = Input.Accomplished?.Trim();
            w.Skills = skills;
            w.Difficulties = Input.Difficulties?.Trim();
            w.Rating = Input.Rating;

            if (submit)
            {
                w.Week = u.Weeks.Count(x => x.IsSubmitted) + 1;
                w.IsSubmitted = true;
                w.SubmittedOn = DateOnly.FromDateTime(DateTime.Today);
            }
        });
    }
}
