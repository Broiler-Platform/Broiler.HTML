using System.Drawing;
using Broiler.Dom;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Layout;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// An image with <c>display: inline-block</c> is on its line as any other is (CSS Display 3 §2), and is reported where it is
/// and as large, and painted there.
/// </summary>
/// <remarks>
/// One that is moved to its place on the line, by a <c>vertical-align</c> or because it is less tall than the line, was
/// reported as tall as it is, but 0px wide and at the left edge of the page. It was painted all the same, but for what goes by
/// its box. The sizes are those of Chromium 159.
/// </remarks>
public sealed class InlineBlockImageTests
{
    private static readonly BColor Red = BColor.FromArgb(255, 220, 30, 30);

    /// <summary>
    /// Skips the tests where Broiler.Layout does not say how wide the box of such an image is. That is asked of the box itself,
    /// and not of what is reported of it.
    /// </summary>
    public InlineBlockImageTests()
    {
        using var container = TiledPaint.Lay(Line("", $"<img src=\"{TestContent.Picture()}\" style=\"display: inline-block; vertical-align: top\">"), 200, 100);

        Assert.SkipWhen(
            Image(container.LatestFragmentTree!)!.Size.Width == 0, "This Broiler.Layout gives an image with display: inline-block no width, as 0.1.0-preview.28 does.");

        static Fragment? Image(Fragment fragment) =>
            fragment.ImageHandle is not null ? fragment : fragment.Children.Select(Image).FirstOrDefault(static image => image is not null);
    }

    /// <summary>
    /// The image is twice as wide as tall, in 16px text. In each of the two lines the first two are moved, and the third is as
    /// tall as the line above its baseline, and stays at its top.
    /// </summary>
    [Theory]
    [InlineData("", "width: 20px; vertical-align: top", 20, 10)]
    [InlineData("", "width: 29px; vertical-align: top", 29, 14.5)]
    [InlineData("", "width: 30px; vertical-align: top", 30, 15)]
    [InlineData("line-height: 60px", "width: 20px", 20, 10)]
    [InlineData("line-height: 60px", "width: 61px", 61, 30.5)]
    [InlineData("line-height: 60px", "width: 70px", 70, 35)]
    [InlineData("", "width: 20px", 20, 10)]
    [InlineData("line-height: 60px", "width: 20px; vertical-align: middle", 20, 10)]
    [InlineData("line-height: 60px; text-align: center", "width: 20px", 20, 10)]
    [InlineData("line-height: 60px", "width: 20px; vertical-align: top; margin: 6px; border: 5px solid; padding: 1px 2px 3px 4px", 36, 24)]
    public void It_Is_Reported_As_Large_As_It_Is(string line, string style, float width, float height)
    {
        var inline = Reported("inline");

        Assert.Equal(new SizeF(width, height), inline.BorderBox.Size);
        Assert.Equal(inline, Reported("inline-block"));
        Assert.Equal(inline, Reported("inline-flex"));

        BoxGeometry Reported(string display) =>
            ReportedOf("img", Line(line, $"a <img src=\"{TestContent.Picture()}\" style=\"display: {display}; {style}\">"));
    }

    /// <summary>An <c>&lt;object&gt;</c> with a picture is an inline-block without a style.</summary>
    [Fact]
    public void So_Is_An_Object_With_A_Picture() =>
        Assert.Equal(new SizeF(20, 10), ReportedOf("object", Line("line-height: 60px", $"<object data=\"{TestContent.Picture()}\"></object>")).BorderBox.Size);

    /// <summary>
    /// What goes by the box of the image is painted as for an inline one, whose middle is at <paramref name="x"/>,
    /// <paramref name="y"/> then. The first clipped all of the image away, and the others put it somewhere else.
    /// </summary>
    [Theory]
    [InlineData("overflow: hidden", 70, 61)]
    [InlineData("transform: rotate(90deg)", 70, 61)]
    [InlineData("transform: scale(2)", 70, 61)]
    [InlineData("transform: translate(50%, 100%)", 90, 81)]
    public void It_Is_Painted_Where_It_Is(string style, int x, int y)
    {
        using var inline = Paint("inline");
        using var inlineBlock = Paint("inline-block");

        Assert.Equal(Red, inline.GetPixel(x, y));
        TestContent.AssertSame(inline, inlineBlock);

        BBitmap Paint(string display) => TestContent.Paint(
            Line("line-height: 60px; padding: 40px 50px", $"<img src=\"{TestContent.Picture(Red)}\" style=\"display: {display}; width: 40px; vertical-align: 5px; {style}\">"), 200, 140);
    }

    private static string Line(string style, string content) => $"<div style=\"font-size: 16px; {style}\">{content}</div>";

    /// <summary>What a script is told of the one element <paramref name="name"/> on a page with this body.</summary>
    private static BoxGeometry ReportedOf(string name, string body)
    {
        var document = Broiler.Dom.Html.HtmlDocumentParser.ParseDocument($"<!DOCTYPE html><html><body>{body}</body></html>").Document;
        using var container = TestContent.Container();
        TestContent.SetDocument(container, document, baseUrl: "https://example.test/");

        var geometry = container.GetLayoutGeometry(new SizeF(800, 600));
        return geometry[document.Descendants().OfType<DomElement>().Single(element => element.LocalName == name)];
    }
}
