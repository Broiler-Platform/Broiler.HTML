using Broiler.Graphics.Color;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// Where a gradient lies in a box with a border and padding (CSS Backgrounds 3 §3.7), in pixels, as Chromium draws
/// it. The box is 200 by 100 pixels.
/// </summary>
/// <remarks>
/// Every kind of gradient was sized and placed by the border box, whatever <c>background-origin</c> said.
/// <see cref="LayeredBackgroundTests"/> mostly compares backgrounds with each other, which does not show where
/// all of them are.
/// </remarks>
public sealed class BorderedGradientTests
{
    private const string Edges = "border:solid transparent;border-width:4px 30px 10px 20px;padding:3px 7px 11px 13px;";

    /// <summary>A gradient that does not repeat fills the box it is placed in, and no more.</summary>
    [Theory]
    [InlineData("", 20, 4, 170, 90)]
    [InlineData("background-origin:padding-box", 20, 4, 170, 90)]
    [InlineData("background-origin:border-box", 0, 0, 200, 100)]
    [InlineData("background-origin:content-box", 33, 7, 163, 79)]
    public void It_Fills_The_Box_It_Is_Placed_In(string origin, int left, int top, int right, int bottom)
    {
        foreach (string kind in new[] { "linear", "radial", "conic" })
        {
            using var image = Paint($"{Edges}background:{kind}-gradient(lime,lime) no-repeat;{origin}");
            for (int y = 0; y < 100; y++)
            {
                for (int x = 0; x < 200; x++)
                {
                    bool isInside = x >= left && x < right && y >= top && y < bottom;
                    Assert.Equal(isInside ? BColor.FromArgb(255, 0, 255, 0) : BColor.White, image.GetPixel(x, y));
                }
            }
        }
    }

    /// <summary>The ellipse that reaches the closest sides reaches those of the padding box, not of the border.</summary>
    [Fact]
    public void A_Radial_One_Has_Its_Shape_From_The_Padding_Box()
    {
        using var image = Paint($"{Edges}background:radial-gradient(closest-side,black 100%,white 100%)");
        for (int y = 4; y < 90; y++)
        {
            for (int x = 20; x < 170; x++)
            {
                double across = (x + 0.5 - 95) / 75, down = (y + 0.5 - 47) / 43;
                double distance = Math.Sqrt(across * across + down * down);
                if (Math.Abs(distance - 1) > 0.001)
                    Assert.Equal(distance < 1 ? BColor.Black : BColor.White, image.GetPixel(x, y));
            }
        }
    }

    /// <summary>
    /// The usual way to a border in the colours of a gradient: one that starts at the edge of the border, and on it
    /// another that ends where the border does.
    /// </summary>
    [Fact]
    public void A_Border_Can_Be_Made_Of_One()
    {
        const string Style = "border:10px solid transparent;" +
            "background:linear-gradient(white,white) padding-box,linear-gradient(90deg,red 50%,blue 50%) border-box";

        using var image = Paint(Style);
        for (int y = 0; y < 100; y++)
        {
            for (int x = 0; x < 200; x++)
            {
                bool isBorder = x < 10 || x >= 190 || y < 10 || y >= 90;
                var expected = !isBorder ? BColor.White : x < 100 ? BColor.FromArgb(255, 255, 0, 0) : BColor.FromArgb(255, 0, 0, 255);
                Assert.Equal(expected, image.GetPixel(x, y));
            }
        }

        WindowPaint.AssertLikeAnImage(Box(Style));
    }

    private static string Box(string style) =>
        $"<div style=\"box-sizing:border-box;width:200px;height:100px;{style}\"></div>";

    private static BBitmap Paint(string style)
    {
        using var container = TiledPaint.Lay(Box(style), 200, 100);
        return TiledPaint.Of(container, 200, 100, tiles: 1).Image;
    }
}
