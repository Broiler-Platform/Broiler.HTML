using System.Drawing;
using Broiler.Dom.Html;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// What script is told of the box of an inline element is the box that is the containing block of what is positioned in the element: as tall as
/// its font on each line, whatever it holds (CSS 2.1 §10.6.1 and §10.1).
/// </summary>
/// <remarks>
/// Script was told of a box around all that is in the element, and a script that places a menu by that had it in another place than the page. All
/// places are those in Chromium with Arial, but for the ascent and the height of the font. A machine without Arial would lay the pages out in
/// another font, of another height, so they bring a font with its measures.
/// </remarks>
public sealed class ReportedInlineBoxTests
{
    private const string Box = "<i style=\"display:inline-block;width:40px;height:80px\"></i>";

    /// <summary>The font "Measured": the ascent, the descent and the widths of Arial.</summary>
    private static readonly string Face = "@font-face{font-family:Measured;src:url(data:font/ttf;base64," + Convert.ToBase64String(RectangleFont.Build(
        905, 212, missing: null, new RectangleFont.Glyph('a', 556, 0, 0, 500, 500), new RectangleFont.Glyph('b', 556, 0, 0, 500, 700))) + ")}";

    /// <param name="page">What is on the page, with a <c>*</c> for what tells of the containing block, in the element <c>a</c>.</param>
    /// <param name="expected">The left, top, width and height of its border box.</param>
    /// <param name="border">The width of its border.</param>
    [Theory]
    [InlineData("<a>BOX*</a>", "0 62 40 22")]
    [InlineData("<a>ab*</a>BOX", "0 62 22 22")]
    [InlineData("<a><b>BOX</b>*</a>", "0 62 40 22")]
    [InlineData("<a><b style=\"padding:10px;border:3px solid\">BOX</b>*</a>", "0 62 66 22")]
    [InlineData("<a style=\"padding:3px 5px;border:2px solid\">BOX*</a>", "0 57 54 32", 2)]
    [InlineData("<a><i style=\"display:inline-block;width:8px;height:8px\"></i>*</a>", "0 4 8 22")]
    [InlineData("<a style=\"left:7px;top:11px\">BOX*</a>", "7 73 40 22")]
    [InlineData("<a style=\"vertical-align:top\">BOX*</a>", "0 62 40 22")]
    [InlineData("<div style=\"display:flex;align-items:center;height:200px\"><div><a>BOX*</a></div></div>", "0 118 40 22")]
    [InlineData("<table style=\"border-spacing:0;height:200px\"><tr><td style=\"padding:0;vertical-align:middle\"><a>BOX*</a></table>", "0 118 40 22")]
    [InlineData("<a>ab<br>BOX*</a>", "0 4 40 110")]
    [InlineData("<div style=\"direction:rtl;width:300px\"><a>BOX*</a></div>", "260 62 40 22")]
    public void It_Is_The_Containing_Block(string page, string expected, int border = 0)
    {
        var (element, first, last) = Reported(page, "font:20px/30px Measured");
        float[] wanted = [.. expected.Split(' ').Select(float.Parse)];

        AssertNear(new RectangleF(wanted[0], wanted[1], wanted[2], wanted[3]), element, 2.1f);

        // On several lines, or on one, the last mark is at the end of the last line.
        Assert.Equal(element.Top + border, first.Top, 0.1f);
        Assert.Equal(element.Bottom - border, last.Bottom, 0.1f);
        Assert.Equal(element.Left + border, first.Left, 0.1f);
        Assert.Equal(element.Right - border, last.Right, 0.1f);
    }

    /// <summary>The page of the report. Chromium has the element at 11, 111 high.</summary>
    [Fact]
    public void It_Is_Not_Around_A_Taller_Inline_Block()
    {
        var (element, first, last) = Reported("<a><i style=\"display:inline-block;width:400px;height:100px\"></i>*</a>", "font-size:100px;line-height:1");

        AssertNear(new RectangleF(0, 11, 400, 111), element, 6);
        Assert.Equal((element.Left, element.Top), (first.Left, first.Top));
        Assert.Equal(element.Bottom, last.Bottom, 0.1f);
    }

    /// <summary>An image is all of its box, with its padding and its border.</summary>
    [Fact]
    public void An_Image_Is_Not_As_Tall_As_The_Font()
    {
        var document = HtmlDocumentParser.ParseDocument(
            $"<!DOCTYPE html><body style=\"margin:0\"><div style=\"font:20px/30px Arial\"><img src=\"{TestContent.Picture()}\" style=\"width:40px;height:80px;padding:3px;border:2px solid\"></div>").Document;
        using var container = TestContent.Container();
        TestContent.SetDocument(container, document, baseUrl: "https://example.test/");
        var (_, box) = container.GetLayoutGeometry(new SizeF(800, 600)).Single(static entry => entry.Key.LocalName == "img");

        Assert.Equal((new SizeF(50, 90), new SizeF(46, 86), new SizeF(40, 80)), (box.BorderBox.Size, box.PaddingBox.Size, box.ContentBox.Size));
    }

    private static (RectangleF Element, RectangleF First, RectangleF Last) Reported(string page, string style)
    {
        const string marks = "<u style=\"position:absolute;left:0;top:0;width:1px;height:1px\"></u><s style=\"position:absolute;right:0;bottom:0;width:1px;height:1px\"></s>";
        string body = page.Replace("BOX", Box).Replace("*", marks);
        var document = HtmlDocumentParser.ParseDocument($"<!DOCTYPE html><style>{Face}body{{margin:0}}a{{position:relative}}</style><div style=\"{style}\">{body}</div>").Document;
        using var container = TestContent.Container();
        TestContent.SetDocument(container, document, baseUrl: "https://example.test/");
        var geometry = container.GetLayoutGeometry(new SizeF(800, 600));

        return (Of("a"), Of("u"), Of("s"));

        RectangleF Of(string name) => geometry.Single(entry => entry.Key.LocalName == name).Value.BorderBox;
    }

    private static void AssertNear(RectangleF expected, RectangleF actual, float tolerance) => Assert.True(
        Math.Abs(expected.Left - actual.Left) <= tolerance && Math.Abs(expected.Top - actual.Top) <= tolerance
        && Math.Abs(expected.Width - actual.Width) <= tolerance && Math.Abs(expected.Height - actual.Height) <= tolerance, $"The box is {actual} instead of {expected}.");
}
