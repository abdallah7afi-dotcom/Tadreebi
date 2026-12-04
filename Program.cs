using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Tadreebi.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages(o =>
{
    // كل الصفحات تحتاج تسجيل دخول ما عدا الصفحة الرئيسية (الترحيبية) وصفحات الحساب
    o.Conventions.AuthorizeFolder("/");
    o.Conventions.AllowAnonymousToPage("/Index");
    o.Conventions.AllowAnonymousToPage("/Error");
    o.Conventions.AllowAnonymousToFolder("/Account");
});

// يجعل النص العربي يظهر كما هو في HTML بدل رموز &#x...;
builder.Services.AddSingleton(HtmlEncoder.Create(
    UnicodeRanges.BasicLatin, UnicodeRanges.Arabic, UnicodeRanges.ArabicPresentationFormsA,
    UnicodeRanges.ArabicPresentationFormsB, UnicodeRanges.GeneralPunctuation, UnicodeRanges.Arrows));

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Account/Login";
        o.AccessDeniedPath = "/Account/Login";
        o.Cookie.Name = "Tadreebi.Auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        // محليًا (HTTP) تعمل مع أي طلب، وعند النشر تصبح Always (HTTPS فقط)
        o.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        o.ExpireTimeSpan = TimeSpan.FromDays(14);
        o.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();

// خلف بروكسي الاستضافة (Render وغيره) نقرأ بروتوكول HTTPS الحقيقي من الترويسات
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

builder.Services.AddSingleton<UserStore>();
builder.Services.AddSingleton<LoginThrottle>();
builder.Services.AddSingleton<AiUsageLimiter>();
builder.Services.AddSingleton<MajorSkillsService>();

builder.Services.AddHttpClient<IAiService, GeminiAiService>(client =>
{
    var baseUrl = builder.Configuration["Gemini:BaseUrl"];
    if (string.IsNullOrWhiteSpace(baseUrl)) baseUrl = "https://generativelanguage.googleapis.com/v1beta/";
    client.BaseAddress = new Uri(baseUrl.EndsWith('/') ? baseUrl : baseUrl + "/");
    client.Timeout = Timeout.InfiniteTimeSpan; // المهلة تُضبط لكل طلب داخل الخدمة (Gemini:TimeoutSeconds)
});

// البديل: أي خدمة متوافقة مع OpenAI. الافتراضي Groq (عدّل Fallback:BaseUrl و Fallback:Model حسب الخدمة)
builder.Services.AddHttpClient<OpenAiCompatClient>(client =>
{
    var baseUrl = builder.Configuration["Fallback:BaseUrl"];
    if (string.IsNullOrWhiteSpace(baseUrl)) baseUrl = "https://api.groq.com/openai/v1/";
    client.BaseAddress = new Uri(baseUrl.EndsWith('/') ? baseUrl : baseUrl + "/");
    client.Timeout = Timeout.InfiniteTimeSpan;
});

var app = builder.Build();

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
}

app.UseStaticFiles();

app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["Cache-Control"] = "no-store";
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    ctx.Response.Headers["Referrer-Policy"] = "same-origin";
    await next();
});

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();

// اقتراح المهارات الجامعية من التخصص (يُستخدم في التسجيل والملف الشخصي)
app.MapGet("/api/major-skills", async (string? major, HttpContext ctx, IAiService ai, MajorSkillsService svc, CancellationToken ct) =>
{
    var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    var r = await svc.GetAsync(ai, major, ip, ct);
    return Results.Json(new { skills = r.Skills, source = r.Source, field = r.Field });
}).AllowAnonymous();

app.Run();
