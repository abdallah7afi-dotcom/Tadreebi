using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Tadreebi.Services;

namespace Tadreebi.Pages.Account;

public class LoginInput
{
    public string? Email { get; set; }
    public string? Password { get; set; }
}

public class LoginModel : PageModel
{
    private readonly UserStore _store;
    private readonly LoginThrottle _throttle;

    public LoginModel(UserStore store, LoginThrottle throttle)
    {
        _store = store;
        _throttle = throttle;
    }

    [BindProperty] public LoginInput Input { get; set; } = new();
    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }

    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToPage("/Home");
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var email = Input.Email?.Trim().ToLowerInvariant() ?? "";
        var password = Input.Password ?? "";
        var key = $"{email}|{HttpContext.Connection.RemoteIpAddress}";

        if (_throttle.IsLocked(key, out var remaining))
        {
            ModelState.AddModelError("", $"محاولات كثيرة خاطئة. جرّب بعد {Math.Ceiling(remaining.TotalMinutes)} دقائق.");
            return Page();
        }

        var user = email.Length is > 0 and <= 254 && password.Length is > 0 and <= 128 ? _store.FindByEmail(email) : null;

        if (user is null)
        {
            PasswordService.BurnTime(password);
        }

        if (user is null || !PasswordService.Verify(password, user.PasswordHash))
        {
            _throttle.Fail(key);
            ModelState.AddModelError("", "البريد الإلكتروني أو كلمة السر غير صحيحة.");
            return Page();
        }

        _throttle.Success(key);

        var identity = new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Name)
        }, CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = true, ExpiresUtc = DateTimeOffset.UtcNow.AddDays(14) });

        return !string.IsNullOrEmpty(ReturnUrl) && Url.IsLocalUrl(ReturnUrl)
            ? LocalRedirect(ReturnUrl)
            : RedirectToPage("/Home");
    }
}
