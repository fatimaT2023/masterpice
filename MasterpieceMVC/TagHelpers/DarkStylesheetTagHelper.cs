using MasterpieceMVC.Services;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MasterpieceMVC.TagHelpers;

// In dark mode every style file of ours is asked for as "file.css?m=dark" (Services/DarkCss.cs).
// The address has to differ from the light one: browsers keep "file.css?v=..." for a year.
[HtmlTargetElement("link", Attributes = "[rel=stylesheet]", TagStructure = TagStructure.WithoutEndTag)]
public class DarkStylesheetTagHelper : TagHelper
{
    public override int Order => 1000; // after asp-append-version

    [ViewContext, HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = default!;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (!DarkCss.IsDark(ViewContext.HttpContext.Request)) return;
        var href = (context.AllAttributes["href"]?.Value?.ToString() ?? "").Split('?')[0];
        if (href.StartsWith('/') && !href.StartsWith("//") && !href.StartsWith("/lib/") && !href.EndsWith("/dark.css"))
            output.Attributes.SetAttribute("href", href + "?m=dark");
    }
}
