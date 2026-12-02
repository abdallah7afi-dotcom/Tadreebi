using Microsoft.AspNetCore.Mvc;
using Tadreebi.Models;
using Tadreebi.Services;

namespace Tadreebi.Pages;

public class ProfileInput : SkillsPlaceInput
{
    public string? Name { get; set; }
}

public class ProfileModel : AppPageModel
{
    public ProfileModel(UserStore store) : base(store) { }

    [BindProperty] public ProfileInput Input { get; set; } = new();
    [TempData] public string? Message { get; set; }
    public bool Editing { get; private set; }

    public int Completed => Me.Tasks.Count(t => t.State == TaskState.Completed);

    public void OnGet(bool edit = false)
    {
        Editing = edit;
        Input = new ProfileInput
        {
            Name = Me.Name,
            Skills = Me.UniversitySkills.Where(s => SkillsPlaceHelper.CommonSkills.Contains(s)).ToArray(),
            OtherSkills = string.Join("، ", Me.UniversitySkills.Where(s => !SkillsPlaceHelper.CommonSkills.Contains(s))),
            NoSkills = Me.NoUniversitySkills,
            TrainingPlace = Me.TrainingPlace,
            NoPlace = Me.NoTrainingPlace
        };
    }

    public IActionResult OnPost()
    {
        var name = Input.Name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length < 2 || name.Length > 80)
            ModelState.AddModelError("", "اكتب اسمك (من حرفين إلى 80 حرفًا).");

        var values = SkillsPlaceHelper.Parse(Input, ModelState);

        if (!ModelState.IsValid || values is null)
        {
            Editing = true;
            return Page();
        }

        Store.Update(Me, u =>
        {
            u.Name = name!;
            u.UniversitySkills = values.Skills;
            u.NoUniversitySkills = values.NoSkills;
            u.TrainingPlace = values.Place;
            u.NoTrainingPlace = values.NoPlace;
        });

        Message = "تم حفظ بياناتك. سجّل الدخول من جديد لتظهر إذا تغيّر اسمك في الأعلى.";
        return RedirectToPage();
    }
}
