using System.Drawing;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// What is absolutely positioned in vertical text is where it would be in the text, and where its insets have it in an inline element that
/// it is placed by, whether it is a picture, one that could not be loaded, or anything else.
/// </summary>
/// <remarks>
/// It went by lines across the page: it was at the start of the text, and one in an inline element away from that. All places are those in
/// Chromium 159, from the top left of a block of 300px by 200px, with characters 8px wide and 16px high.
/// </remarks>
public sealed class PlacedInVerticalTextTests : IDisposable
{
    private const string Picture = "data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%2240%22 height=%2220%22/%3E";

    private readonly LoopbackHttpServer _server = new(static request => request.Path == "/font.ttf"
        ? LoopbackResponse.Ok("application/x-truetype-font", RectangleFont.Build(
            missing: null, new RectangleFont.Glyph(' ', 500, 0, 0, 0, 0), new RectangleFont.Glyph('L', 500, 0, 0, 100, 700)))
        : LoopbackResponse.NotFound());

    public void Dispose() => _server.Dispose();

    /// <param name="inText">Its place in a block of 100px by 80px, behind three characters.</param>
    /// <param name="belowLine">The same for a block, which is where the next line would begin, whether the text goes on or not.</param>
    /// <param name="leftTop">Its place in an inline element, 2px from the left and 3px from the top of that.</param>
    /// <param name="rightBottom">The same from the right and the bottom.</param>
    [Theory]
    [InlineData("vertical-rl", "ltr", "190,24", "174,0", "216,35", "188,49")]
    [InlineData("vertical-rl", "rtl", "190,156", "174,180", "216,163", "188,177")]
    [InlineData("vertical-lr", "ltr", "70,24", "86,0", "72,35", "44,49")]
    [InlineData("vertical-lr", "rtl", "70,156", "86,180", "72,163", "44,177")]
    [InlineData("sideways-lr", "ltr", "70,156", "86,180", "72,131", "44,145")]
    [InlineData("sideways-lr", "rtl", "70,24", "86,0", "72,3", "44,17")]
    [InlineData("sideways-rl", "ltr", "190,24", "174,0", "216,35", "188,49")]
    [InlineData("sideways-rl", "rtl", "190,156", "174,180", "216,163", "188,177")]
    public void It_Goes_By_The_Lines_Down_The_Page(string writingMode, string direction, string inText, string belowLine, string leftTop, string rightBottom)
    {
        foreach (string placed in new[] { "<span *></span>", $"<img src=\"{Picture}\" *>", "<img src=\"data:image/png,x\" alt=\"L\" *>" })
        {
            Assert.Equal(inText + " 40x20", PlaceOf(placed, "", "<div style=\"position:relative;width:100px;height:80px\">LLL*</div>"));
            Assert.Equal(leftTop + " 40x20", PlaceOf(placed, "left:2px;top:3px", "<div>LLL <span style=\"position:relative\">LLLLL*</span></div>"));
            Assert.Equal(rightBottom + " 40x20", PlaceOf(placed, "right:2px;bottom:3px", "<div>LLL <span style=\"position:relative\">LLLLL*</span></div>"));
        }

        foreach (string text in new[] { "LLL*", "LLL*LLL" })
            Assert.Equal(belowLine + " 40x20", PlaceOf("<div *></div>", "", $"<div style=\"position:relative;width:100px;height:80px\">{text}</div>"));

        string PlaceOf(string placed, string insets, string content)
        {
            placed = placed.Replace("*", $"id=\"placed\" style=\"position:absolute;width:40px;height:20px;{insets}\"", StringComparison.Ordinal);
            string family = "Rectangles" + Guid.NewGuid().ToString("N")[..8];
            using HtmlContainer container = TestContent.Container();
            container.MaxSize = new SizeF(500, 400);
            TestContent.Render(container, $$"""
                <!DOCTYPE html><html><head><style>
                @font-face { font-family: "{{family}}"; src: url({{_server.Url("/font.ttf")}}); }
                body { margin: 0; font: 16px/1 {{family}}; }
                </style></head><body><div style="width:300px;height:200px;writing-mode:{{writingMode}};direction:{{direction}}"><div style="width:70px;height:30px"></div>{{content.Replace("*", placed, StringComparison.Ordinal)}}</div></body></html>
                """, _server.Url("/page"));

            RectangleF place = container.GetElementRectangle("placed") ?? throw new InvalidOperationException("It has no place.");
            return FormattableString.Invariant($"{Math.Round(place.X, 2)},{Math.Round(place.Y, 2)} {Math.Round(place.Width, 2)}x{Math.Round(place.Height, 2)}");
        }
    }
}
