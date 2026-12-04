using System.Net.Mail;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Tadreebi.Models;
using Tadreebi.Services;

namespace Tadreebi.Pages.Account;

public class RegisterInput : SkillsPlaceInput
{
    public string? Name { get; set; }
    public string? Email { get; set; }
    public string? Password { get; set; }
    public string? ConfirmPassword { get; set; }
}

public class RegisterModel : PageModel
{
    private readonly UserStore _store;
    public RegisterModel(UserStore store) => _store = store;

    [BindProperty] public RegisterInput Input { get; set; } = new();

    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToPage("/Home");
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var name = Input.Name?.Trim();
        var email = Input.Email?.Trim().ToLowerInvariant();
        var password = Input.Password ?? "";

        if (string.IsNullOrEmpty(name) || name.Length < 2 || name.Length > 80)
            ModelState.AddModelError("", "اكتب اسمك (من حرفين إلى 80 حرفًا).");

        if (!IsValidEmail(email))
            ModelState.AddModelError("", "اكتب بريدًا إلكترونيًا صحيحًا.");

        if (password.Length < 8 || password.Length > 128)
            ModelState.AddModelError("", "كلمة السر لازم تكون 8 أحرف على الأقل.");
        else if (password != Input.ConfirmPassword)
            ModelState.AddModelError("", "كلمة السر وتأكيدها غير متطابقتين.");

        var values = SkillsPlaceHelper.Parse(Input, ModelState);

        if (!ModelState.IsValid || values is null) return Page();

        var user = new User
        {
            Name = name!,
            Email = email!,
            PasswordHash = PasswordService.Hash(password),
            Major = values.Major,
            UniversitySkills = values.Skills,
            NoUniversitySkills = values.NoSkills,
            TrainingPlace = values.Place,
            NoTrainingPlace = values.NoPlace
        };

        if (!_store.TryAdd(user))
        {
            ModelState.AddModelError("", "هذا البريد مسجّل من قبل. سجّل الدخول بدل إنشاء حساب جديد.");
            return Page();
        }

        await SignInAsync(user);
        return RedirectToPage("/Home");
    }

    private async Task SignInAsync(User user)
    {
        var identity = new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Name)
        }, CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = true, ExpiresUtc = DateTimeOffset.UtcNow.AddDays(14) });
    }

    private static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrEmpty(email) || email.Length > 254) return false;
        if (!MailAddress.TryCreate(email, out var addr) || addr.Address != email) return false;
        var at = email.LastIndexOf('@');
        return at > 0 && email.IndexOf('.', at) > at + 1 && !email.EndsWith('.');
    }
}
