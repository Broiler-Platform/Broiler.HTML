using System;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// The colours in the attributes of the <c>&lt;body&gt;</c> (HTML Standard §15.3.2, The page): <c>text</c> for the
/// page's text, <c>link</c> for its links, <c>vlink</c> for the visited ones and <c>alink</c> for a pressed one.
/// </summary>
/// <remarks>
/// Other attributes become values of their element's box. These become rules, since three of them are for links
/// anywhere on the page.
/// </remarks>
internal static class BodyColors
{
    /// <summary>
    /// The rules they stand for in the document whose boxes are under <paramref name="root"/>, or null when it has none.
    /// </summary>
    /// <remarks>
    /// The body is looked up in the boxes, which are alike for every document. <c>DomDocument.Body</c> finds none where a
    /// host wrapped the page in an element, and that of the page around it for a frame in the same tree.
    /// </remarks>
    public static CssStyleSheet? StyleSheetOf(CssBox root)
    {
        if (ChildOf(ChildOf(root, "html"), "body")?.HtmlTag is not { } body)
            return null;

        var rules = Rule("text", "body") + Rule("link", ":link") + Rule("vlink", ":visited") + Rule("alink", ":link:active, :visited:active");
        return rules.Length == 0 ? null : new CssParser().ParseStyleSheet(rules);

        string Rule(string attribute, string selector) =>
            LegacyColor.ToCss(body.TryGetAttribute(attribute) ?? string.Empty) is { } color ? $"{selector} {{ color: {color} }}\n" : string.Empty;

        static CssBox? ChildOf(CssBox? parent, string name) =>
            parent?.Boxes.Find(box => name.Equals(box.HtmlTag?.Name, StringComparison.OrdinalIgnoreCase));
    }
}
