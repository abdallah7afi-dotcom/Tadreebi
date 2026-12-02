using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Filters;
using Tadreebi.Models;
using Tadreebi.Services;

namespace Tadreebi.Pages;

/// <summary>أساس كل الصفحات المحمية: يحمّل المستخدم الحالي أو يسجّل خروجه إذا لم يعد موجودًا.</summary>
public abstract class AppPageModel : PageModel
{
    protected AppPageModel(UserStore store) => Store = store;

    protected UserStore Store { get; }

    public User Me { get; private set; } = null!;

    public override void OnPageHandlerExecuting(PageHandlerExecutingContext context)
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (Guid.TryParse(id, out var guid) && Store.FindById(guid) is { } user)
        {
            Me = user;
            base.OnPageHandlerExecuting(context);
            return;
        }

        context.Result = new SignOutResult(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new AuthenticationProperties { RedirectUri = "/" });
    }
}
