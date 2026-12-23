using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Mvc.TagHelpers;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MasterpieceMVC.TagHelpers;

// <a glass="deep" asp-action="Register">Get Started</a>
// Adds the wrapper, shadow and label that home/glass-button.css needs. Tones: deep, clear, mint, night.
[HtmlTargetElement("a", Attributes = "glass")]
public class GlassButtonTagHelper : TagHelper
{
    public string Glass { get; set; } = "deep";

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.AddClass("glass-button", HtmlEncoder.Default);
        output.AddClass("is-" + Glass, HtmlEncoder.Default);
        output.PreElement.AppendHtml("<span class=\"glass-wrap\">");
        output.PreContent.AppendHtml("<span class=\"glass-label\">");
        output.PostContent.AppendHtml("</span>");
        output.PostElement.AppendHtml("<span class=\"glass-shadow\" aria-hidden=\"true\"></span></span>");
    }
}
