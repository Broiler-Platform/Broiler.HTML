using System.Drawing;
using System.Text.RegularExpressions;
using Broiler.CSS;
using Broiler.HTML.Core;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// The styles of <c>::before</c> and <c>::after</c> are resolved for every element only when the page's own
/// CSS names them; the one box the built-in sheet generates, <c>br:before</c>, is there either way.
/// </summary>
public sealed partial class GeneratedContentLookupTests
{
    private const string Body = """
        <h1>Title</h1><p>one<br>two<br><br><b>three</b><br></p><br>
        <ul><li>item<ul><li>nested</li></ul></li></ul>
        <details open><summary>Summary</summary>Details</details>
        <table border="1"><tr><th>head</th><td>cell<br>line</td></tr></table>
        <form><input value="text"> <button>Button</button> <select><option>option</option></select></form>
        <q>quoted</q> <hr><pre>pre
        formatted</pre>
        """;

    /// <summary>
    /// The builder asks for <c>br:before</c> by name. Another rule with <c>content</c> in the default sheet
    /// would have no effect until <c>LayoutTreeBuilder.GeneratesPseudoElements</c> knows of it.
    /// </summary>
    [Fact]
    public void The_Built_In_Sheet_Generates_Content_For_Br_Only()
    {
        var sheet = Comment().Replace(CssDefaults.DefaultStyleSheet, "");

        var selectors = Rule().Matches(sheet)
            .Where(static rule => rule.Groups[1].Value.Contains(":before") || rule.Groups[1].Value.Contains(":after"))
            .Where(static rule => Content().IsMatch(rule.Groups[2].Value))
            .Select(static rule => rule.Groups[1].Value.Trim());

        Assert.Equal(["br:before"], selectors);
    }

    /// <summary>
    /// A rule that names the pseudo-elements and matches nothing makes the builder resolve them for every
    /// element, and changes no box.
    /// </summary>
    [Fact]
    public void Resolving_Them_For_Every_Element_Changes_No_Box()
    {
        var asked = Tree(".none::before, .none::after { content: \"x\" }");
        var notAsked = Tree(".none { color: red }");

        Assert.Equal(asked, notAsked);

        static string Tree(string css)
        {
            using var container = Laid($"<!DOCTYPE html><html><head><style>{css}</style></head><body>{Body}</body></html>", null);
            return FragmentJsonDumper.ToJson(container.LatestFragmentTree ?? throw new InvalidOperationException("No fragment tree."));
        }
    }

    /// <summary>A sheet a host gives in place of the built-in one generates its content.</summary>
    [Fact]
    public void A_Hosts_Own_Sheet_Generates_Content()
    {
        var styles = new HtmlStyleSet(userAgentStyleSheet: new CssParser().ParseStyleSheet(
            "html, body, p { display: block } p::before { content: \"generated\" }"));

        using var container = Laid("<!DOCTYPE html><html><body><p>text</p></body></html>", styles);

        Assert.Contains("generated", container.CreateDisplayList().Items.OfType<DrawTextItem>().Select(static item => item.Text));
    }

    private static HtmlContainer Laid(string page, HtmlStyleSet? styles)
    {
        var container = TestContent.Container();
        container.MaxSize = new SizeF(400, 600);
        container.SetHtmlWithStyleSet(page, styles, "https://example.test/");
        container.PerformLayout();
        return container;
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"([^{}]+)\{([^{}]*)\}")]
    private static partial Regex Rule();

    [GeneratedRegex(@"(^|[;\s])content\s*:")]
    private static partial Regex Content();
}
