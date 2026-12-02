using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Tadreebi.Pages;

/// <summary>حقول المهارات الجامعية ومكان التدريب (مشتركة بين التسجيل والملف الشخصي).</summary>
public class SkillsPlaceInput
{
    public string[]? Skills { get; set; }
    public string? OtherSkills { get; set; }
    public bool NoSkills { get; set; }
    public string? TrainingPlace { get; set; }
    public bool NoPlace { get; set; }
}

public record SkillsPlaceValues(List<string> Skills, bool NoSkills, string? Place, bool NoPlace);

public static class SkillsPlaceHelper
{
    public static readonly string[] CommonSkills =
    {
        "SQL", "تحليل المتطلبات", "تصميم قواعد البيانات", "Python", "Java", "C#",
        "تطوير الويب", "تحليل البيانات", "الشبكات", "الأمن السيبراني"
    };

    /// <summary>يتحقق من الحقول. يرجع null إذا أضاف أخطاء إلى ModelState.</summary>
    public static SkillsPlaceValues? Parse(SkillsPlaceInput input, ModelStateDictionary state)
    {
        var errors = 0;

        var skills = new List<string>();
        if (!input.NoSkills)
        {
            skills.AddRange(input.Skills ?? Array.Empty<string>());
            if (!string.IsNullOrWhiteSpace(input.OtherSkills))
                skills.AddRange(input.OtherSkills.Split(new[] { ',', '،', '\n', ';', '؛' },
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

            skills = skills.Select(s => s.Trim()).Where(s => s.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            if (skills.Count == 0)
            {
                state.AddModelError("", "اختر مهاراتك الجامعية أو اختر «لا يوجد».");
                errors++;
            }
            else if (skills.Count > 20 || skills.Any(s => s.Length > 50))
            {
                state.AddModelError("", "المهارات كثيرة أو طويلة. اكتب حتى 20 مهارة، وكل مهارة لا تزيد عن 50 حرفًا.");
                errors++;
            }
        }

        string? place = null;
        if (!input.NoPlace)
        {
            place = input.TrainingPlace?.Trim();
            if (string.IsNullOrEmpty(place))
            {
                state.AddModelError("", "اكتب مكان التدريب أو اختر «لا يوجد».");
                errors++;
            }
            else if (place.Length > 100)
            {
                state.AddModelError("", "مكان التدريب طويل جدًا (الحد 100 حرف).");
                errors++;
            }
        }

        return errors > 0 ? null : new SkillsPlaceValues(skills, input.NoSkills, place, input.NoPlace);
    }
}
