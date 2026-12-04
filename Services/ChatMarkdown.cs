using System.Text.RegularExpressions;
using Markdig;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Microsoft.AspNetCore.Html;

namespace Tadreebi.Services;

/// <summary>
/// يحوّل رد الذكاء الاصطناعي (Markdown) إلى HTML آمن: عناوين وقوائم وجداول وخط عريض بدل رموز ## و **.
/// كود HTML الخام معطّل، والروابط تقتصر على http/https/mailto، والصور تُحوّل لروابط.
/// </summary>
public static class ChatMarkdown
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()      // جداول، قوائم، روابط تلقائية، ...
        .DisableHtml()                // أي وسم HTML في النص يظهر كنص عادي
        .Build();

    public static IHtmlContent Render(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return HtmlString.Empty;

        // <br> داخل الجداول يكسر الصف، فنستبدله بفاصل بسيط
        text = Regex.Replace(text, @"<br\s*/?>", " / ", RegexOptions.IgnoreCase);

        var doc = Markdown.Parse(text, Pipeline);

        // سطر جديد في النص = سطر جديد في العرض
        foreach (var br in doc.Descendants<LineBreakInline>())
            br.IsHard = true;

        foreach (var link in doc.Descendants<LinkInline>().ToList())
        {
            link.IsImage = false; // لا نعرض صورًا من روابط خارجية
            var url = link.Url ?? "";
            var safe = url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                       || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                       || url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase);
            link.Url = safe ? url : "#";
            if (safe)
            {
                var attrs = link.GetAttributes();
                attrs.AddProperty("target", "_blank");
                attrs.AddProperty("rel", "noopener noreferrer nofollow");
            }
        }
        return new HtmlString(doc.ToHtml(Pipeline));
    }
}
