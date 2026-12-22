using System.Drawing;
using Broiler.Dom.Html;
using Broiler.HTML.Core;
using Broiler.HTML.Image;
using Broiler.HTML.Orchestration.Parse;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// The text of a form control does not have the <c>word-spacing</c> of the page around it, which browsers reset in their
/// own style sheet. It has one that the page gives to the control itself.
/// </summary>
/// <remarks>
/// In an element with <c>word-spacing: 10px</c>, a space in a button was 18px wide where Chromium has 8px. That takes a
/// Broiler.Layout that lets text inherit it. The one in use when this was written does not, so the tests of the text wait for
/// the next one, and the style is tested by itself.
/// </remarks>
public sealed class ControlWordSpacingTests
{
    [Theory]
    [InlineData("", "", "normal")]
    [InlineData("", "word-spacing: 5px", "5px")]
    [InlineData("", "word-spacing: inherit", "10px")]
    // Any rule of the page counts more than those of the browser.
    [InlineData("* { word-spacing: 5px }", "", "5px")]
    public void The_Style_Of_A_Control_Has_Only_A_Word_Spacing_Of_Its_Own(string sheet, string style, string expected)
    {
        foreach (string name in new[] { "button", "input", "select", "textarea" })
        {
            var document = HtmlDocumentParser.ParseDocument(
                $"<!DOCTYPE html><html><body style=\"word-spacing: 10px\"><{name} id=\"control\" style=\"{style}\"></body></html>").Document;
            var engine = SharedRendererCascade.BuildEngine(document, HtmlStyleSet.Parse(sheet), 800, 600)!;

            Assert.Equal(expected, engine.GetComputedStyle(document.GetElementById("control")!).GetPropertyValue("word-spacing"));
        }
    }

    [Theory]
    [InlineData("<button STYLE>aa bb</button>")]
    [InlineData("<button STYLE><b>aa bb</b></button>")]
    [InlineData("<input STYLE value=\"aa bb\">")]
    [InlineData("<input STYLE type=\"submit\" value=\"aa bb\">")]
    [InlineData("<select STYLE><option>aa bb</option></select>")]
    [InlineData("<textarea STYLE>aa bb</textarea>")]
    public void The_Text_Of_A_Control_Has_Only_A_Word_Spacing_Of_Its_Own(string control)
    {
        SkipUnlessTextIsSpaced();

        float space = SpaceIn(control);

        Assert.Equal(space, SpaceIn($"<div style=\"word-spacing: 10px\">{control}</div>"), 0.01f);
        Assert.Equal(space + 5, SpaceIn(control.Replace("STYLE", "style=\"word-spacing: 5px\"")), 0.01f);
    }

    /// <summary>Skips a test of the <c>word-spacing</c> of text where Broiler.Layout has none, as in 0.1.0-preview.27.</summary>
    internal static void SkipUnlessTextIsSpaced() =>
        Assert.SkipUnless(SpaceIn("<p style=\"word-spacing: 50px\">aa bb</p>") > 50, "This Broiler.Layout gives text no word spacing.");

    /// <summary>How far apart the words <c>aa</c> and <c>bb</c> are in <paramref name="body"/>.</summary>
    private static float SpaceIn(string body)
    {
        using var container = new HtmlContainer { MaxSize = new SizeF(800, 600) };
        container.SetHtmlWithStyleSet("<!DOCTYPE html><html><body>" + body + "</body></html>");
        container.PerformLayout();
        var words = container.CreateDisplayList().Items.OfType<DrawTextItem>().ToList();

        return Assert.Single(words, static word => word.Text == "bb").Bounds.Left - Assert.Single(words, static word => word.Text == "aa").Bounds.Right;
    }
}
